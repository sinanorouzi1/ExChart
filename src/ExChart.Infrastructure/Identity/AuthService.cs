using System.Security.Cryptography;
using System.Text;
using ExChart.Domain.Persistence;
using ExChart.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ExChart.Infrastructure.Identity;

public sealed record AuthSession(
    IssuedAccessToken Access,
    string RefreshToken,
    DateTimeOffset RefreshExpiresAt,
    Guid SessionId,
    User User,
    Organization Organization,
    OrganizationRole Role);

public sealed record MembershipInfo(
    Guid OrganizationId,
    string Name,
    string Slug,
    OrganizationRole Role,
    DateTimeOffset JoinedAt);

public sealed class AuthException(string code, string message, int statusCode) : Exception(message)
{
    public string Code { get; } = code;

    public int StatusCode { get; } = statusCode;
}

/// <summary>
/// Identity operations. Authorisation of an already-issued token is not done here: the API validates
/// the token, then resolves the tenant and re-checks membership on every request.
/// </summary>
public sealed class AuthService(
    ExChartDbContext db,
    PasswordHasher hasher,
    AccessTokenService accessTokens,
    IOptions<AuthOptions> options,
    TimeProvider time)
{
    private readonly AuthOptions _options = options.Value;

    public async Task<AuthSession> RegisterAsync(
        string email,
        string displayName,
        string password,
        string organizationName,
        string? organizationSlug,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = ValidateRegistration(email, displayName, password, organizationName);

        if (await db.Users.AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken))
        {
            throw new AuthException("email_taken", "An account with this email already exists.", 409);
        }

        var now = time.GetUtcNow();
        var user = User.Create(email, displayName, hasher.Hash(password), now);
        user.PasswordChangedAt = now;

        var slug = await GenerateUniqueSlugAsync(organizationSlug ?? organizationName, cancellationToken);
        var organization = Organization.Create(organizationName, slug, now);
        var membership = new OrganizationMember
        {
            OrganizationId = organization.Id,
            UserId = user.Id,
            Role = OrganizationRole.Owner,
            JoinedAt = now,
        };

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.Users.Add(user);
        db.Organizations.Add(organization);
        db.OrganizationMembers.Add(membership);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            throw new AuthException(
                "registration_conflict",
                "The email or organisation handle is already in use.",
                409);
        }

        var session = await IssueSessionAsync(user, membership, organization, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return session;
    }

    public async Task<AuthSession> LoginAsync(
        string email,
        string password,
        Guid? organizationId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
        {
            throw InvalidCredentials();
        }

        var normalizedEmail = User.NormalizeEmail(email);
        var user = await db.Users.FirstOrDefaultAsync(
            u => u.NormalizedEmail == normalizedEmail, cancellationToken);

        if (user is null)
        {
            // Equalise work with the wrong-password path so timing does not reveal existence.
            hasher.Verify(password, hasher.DummyHash);
            throw InvalidCredentials();
        }

        var now = time.GetUtcNow();
        if (!user.IsActive)
        {
            throw new AuthException("account_inactive", "This account is not active.", 401);
        }

        if (user.LockoutEnd is { } lockoutEnd && lockoutEnd > now)
        {
            throw new AuthException(
                "account_locked",
                $"Too many failed sign-in attempts. Try again after {lockoutEnd:O}.",
                423);
        }

        if (!hasher.Verify(password, user.PasswordHash))
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= _options.MaxFailedLoginAttempts)
            {
                user.FailedLoginCount = 0;
                user.LockoutEnd = now.AddMinutes(_options.LockoutMinutes);
            }

            await db.SaveChangesAsync(cancellationToken);
            throw InvalidCredentials();
        }

        user.FailedLoginCount = 0;
        user.LockoutEnd = null;

        var memberships = await db.OrganizationMembers
            .IgnoreQueryFilters()
            .Include(m => m.Organization)
            .Where(m => m.UserId == user.Id)
            .OrderBy(m => m.JoinedAt)
            .ToListAsync(cancellationToken);

        if (memberships.Count == 0)
        {
            await db.SaveChangesAsync(cancellationToken);
            throw new AuthException(
                "no_organization",
                "This account does not belong to an organisation.",
                403);
        }

        var membership = organizationId is null
            ? memberships[0]
            : memberships.FirstOrDefault(m => m.OrganizationId == organizationId)
              ?? throw new AuthException(
                  "not_a_member",
                  "You are not a member of the requested organisation.",
                  403);

        var organization = membership.Organization
            ?? await db.Organizations.FirstAsync(o => o.Id == membership.OrganizationId, cancellationToken);

        var session = await IssueSessionAsync(user, membership, organization, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return session;
    }

    public async Task<AuthSession> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw new AuthException("refresh_invalid", "A refresh token is required.", 401);
        }

        var now = time.GetUtcNow();
        var hash = HashToken(refreshToken);
        var existing = await db.RefreshTokens.FirstOrDefaultAsync(
            t => t.TokenHash == hash, cancellationToken);

        if (existing is null)
        {
            throw new AuthException("refresh_invalid", "The refresh token is not valid.", 401);
        }

        if (existing.RevokedAt is not null)
        {
            // Reuse of an already-rotated token means it leaked or was replayed. Revoke the whole
            // session so neither the attacker nor the legitimate client can continue with it.
            await RevokeSessionAsync(existing.SessionId, now, cancellationToken);
            throw new AuthException(
                "refresh_reused",
                "This refresh token has already been used. Sign in again.",
                401);
        }

        if (existing.ExpiresAt <= now)
        {
            throw new AuthException("refresh_expired", "The refresh token has expired. Sign in again.", 401);
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == existing.UserId, cancellationToken)
            ?? throw new AuthException("refresh_invalid", "The refresh token is not valid.", 401);

        if (!user.IsActive)
        {
            throw new AuthException("account_inactive", "This account is not active.", 401);
        }

        var membership = await db.OrganizationMembers
            .IgnoreQueryFilters()
            .Include(m => m.Organization)
            .FirstOrDefaultAsync(
                m => m.UserId == existing.UserId && m.OrganizationId == existing.OrganizationId,
                cancellationToken);

        if (membership?.Organization is null)
        {
            await RevokeSessionAsync(existing.SessionId, now, cancellationToken);
            throw new AuthException(
                "not_a_member",
                "You are no longer a member of this organisation.",
                401);
        }

        var (replacement, plaintext) = CreateRefreshToken(
            existing.UserId, existing.OrganizationId, existing.SessionId, now);

        // Rotate atomically: only one concurrent request can claim the active token.
        var rotated = await db.RefreshTokens
            .Where(t => t.Id == existing.Id && t.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(t => t.RevokedAt, now)
                    .SetProperty(t => t.ReplacedByTokenId, replacement.Id),
                cancellationToken);

        if (rotated == 0)
        {
            await RevokeSessionAsync(existing.SessionId, now, cancellationToken);
            throw new AuthException(
                "refresh_reused",
                "This refresh token has already been used. Sign in again.",
                401);
        }

        db.RefreshTokens.Add(replacement);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            await RevokeSessionAsync(existing.SessionId, now, cancellationToken);
            throw new AuthException("refresh_failed", "The session could not be refreshed.", 401);
        }

        var access = accessTokens.Create(user, membership, existing.SessionId);
        return new AuthSession(
            access,
            plaintext,
            replacement.ExpiresAt,
            replacement.SessionId,
            user,
            membership.Organization,
            membership.Role);
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return;
        }

        var hash = HashToken(refreshToken);
        var token = await db.RefreshTokens.FirstOrDefaultAsync(
            t => t.TokenHash == hash, cancellationToken);

        if (token is null)
        {
            return;
        }

        await RevokeSessionAsync(token.SessionId, time.GetUtcNow(), cancellationToken);
    }

    public async Task<AuthSession> SwitchOrganizationAsync(
        Guid userId,
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        var membership = await db.OrganizationMembers
            .IgnoreQueryFilters()
            .Include(m => m.Organization)
            .FirstOrDefaultAsync(
                m => m.UserId == userId && m.OrganizationId == organizationId,
                cancellationToken)
            ?? throw new AuthException(
                "not_a_member",
                "You are not a member of the requested organisation.",
                403);

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new AuthException("account_inactive", "This account is not active.", 401);

        if (!user.IsActive || membership.Organization is null)
        {
            throw new AuthException("account_inactive", "This account is not active.", 401);
        }

        var session = await IssueSessionAsync(user, membership, membership.Organization, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return session;
    }

    public async Task<AuthSession> CreateOrganizationAsync(
        Guid userId,
        string name,
        string? slug,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 200)
        {
            throw new AuthException(
                "organization_name_invalid",
                "The organisation name is required and must be at most 200 characters.",
                400);
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new AuthException("account_inactive", "This account is not active.", 401);

        var now = time.GetUtcNow();
        var uniqueSlug = await GenerateUniqueSlugAsync(slug ?? name, cancellationToken);
        var organization = Organization.Create(name, uniqueSlug, now);
        var membership = new OrganizationMember
        {
            OrganizationId = organization.Id,
            UserId = user.Id,
            Role = OrganizationRole.Owner,
            JoinedAt = now,
        };

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.Organizations.Add(organization);
        db.OrganizationMembers.Add(membership);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            throw new AuthException(
                "organization_conflict",
                "That organisation handle is already in use.",
                409);
        }

        var session = await IssueSessionAsync(user, membership, organization, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return session;
    }

    public async Task ChangePasswordAsync(
        Guid userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(currentPassword) || string.IsNullOrEmpty(newPassword))
        {
            throw new AuthException("password_invalid", "Both the current and new password are required.", 400);
        }

        if (newPassword.Length is < PasswordHasher.MinimumPasswordLength or > PasswordHasher.MaximumPasswordLength)
        {
            throw new AuthException(
                "password_invalid",
                $"The new password must be {PasswordHasher.MinimumPasswordLength}-{PasswordHasher.MaximumPasswordLength} characters.",
                400);
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new AuthException("account_inactive", "This account is not active.", 401);

        if (!user.IsActive)
        {
            throw new AuthException("account_inactive", "This account is not active.", 401);
        }

        if (!hasher.Verify(currentPassword, user.PasswordHash))
        {
            throw new AuthException("invalid_credentials", "The current password is incorrect.", 401);
        }

        user.PasswordHash = hasher.Hash(newPassword);
        user.PasswordChangedAt = time.GetUtcNow();
        user.FailedLoginCount = 0;
        user.LockoutEnd = null;

        // Revoke every refresh token belonging to the user so all other sessions end.
        await db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(t => t.RevokedAt, time.GetUtcNow()),
                cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> IsEmailVerifiedAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        await db.Users
            .Where(u => u.Id == userId)
            .Select(u => u.EmailVerifiedAt != null)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<MembershipInfo>> ListMembershipsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var memberships = await db.OrganizationMembers
            .IgnoreQueryFilters()
            .Include(m => m.Organization)
            .Where(m => m.UserId == userId)
            .OrderBy(m => m.JoinedAt)
            .ToListAsync(cancellationToken);

        return memberships
            .Where(m => m.Organization is not null)
            .Select(m => new MembershipInfo(
                m.OrganizationId,
                m.Organization!.Name,
                m.Organization.Slug,
                m.Role,
                m.JoinedAt))
            .ToList();
    }

    private async Task<AuthSession> IssueSessionAsync(
        User user,
        OrganizationMember membership,
        Organization organization,
        CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var sessionId = Guid.CreateVersion7();
        var (refresh, plaintext) = CreateRefreshToken(
            user.Id, membership.OrganizationId, sessionId, now);
        db.RefreshTokens.Add(refresh);
        await db.SaveChangesAsync(cancellationToken);

        var access = accessTokens.Create(user, membership, sessionId);
        return new AuthSession(
            access,
            plaintext,
            refresh.ExpiresAt,
            sessionId,
            user,
            organization,
            membership.Role);
    }

    private (RefreshToken Token, string Plaintext) CreateRefreshToken(
        Guid userId,
        Guid organizationId,
        Guid sessionId,
        DateTimeOffset now)
    {
        var plaintext = Base64Url(RandomNumberGenerator.GetBytes(64));
        var token = new RefreshToken
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            OrganizationId = organizationId,
            SessionId = sessionId,
            TokenHash = HashToken(plaintext),
            CreatedAt = now,
            ExpiresAt = now.AddDays(_options.RefreshTokenDays),
        };

        return (token, plaintext);
    }

    private Task<int> RevokeSessionAsync(Guid sessionId, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.RefreshTokens
            .Where(t => t.SessionId == sessionId && t.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(t => t.RevokedAt, now),
                cancellationToken);

    private async Task<string> GenerateUniqueSlugAsync(string source, CancellationToken cancellationToken)
    {
        var baseSlug = Slugify(source);
        if (baseSlug.Length < 2)
        {
            throw new AuthException(
                "organization_slug_invalid",
                "The organisation handle must contain at least two letters or digits.",
                400);
        }

        for (var attempt = 0; attempt < 50; attempt++)
        {
            var candidate = attempt == 0
                ? baseSlug
                : $"{baseSlug}-{Convert.ToHexString(RandomNumberGenerator.GetBytes(3)).ToLowerInvariant()}";

            candidate = candidate.Length > 64 ? candidate[..64] : candidate;

            var taken = await db.Organizations.AnyAsync(
                o => o.Slug == candidate, cancellationToken);
            if (!taken)
            {
                return candidate;
            }
        }

        throw new AuthException(
            "organization_slug_conflict",
            "A unique organisation handle could not be generated. Supply one explicitly.",
            409);
    }

    private static string Slugify(string source)
    {
        var builder = new StringBuilder(source.Length);
        foreach (var ch in source.Trim().ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(ch))
            {
                builder.Append(ch);
            }
            else if (ch is ' ' or '-' or '_' or '.')
            {
                if (builder.Length > 0 && builder[^1] != '-')
                {
                    builder.Append('-');
                }
            }
        }

        return builder.ToString().Trim('-');
    }

    private static string ValidateRegistration(string email, string displayName, string password, string organizationName)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Length > 320 || !email.Contains('@', StringComparison.Ordinal) || email.Any(char.IsWhiteSpace))
        {
            throw new AuthException("email_invalid", "Enter a valid email address.", 400);
        }

        if (string.IsNullOrWhiteSpace(displayName) || displayName.Trim().Length is < 2 or > 200)
        {
            throw new AuthException("display_name_invalid", "The display name must be 2-200 characters.", 400);
        }

        if (password.Length is < PasswordHasher.MinimumPasswordLength or > PasswordHasher.MaximumPasswordLength)
        {
            throw new AuthException(
                "password_invalid",
                $"The password must be {PasswordHasher.MinimumPasswordLength}-{PasswordHasher.MaximumPasswordLength} characters.",
                400);
        }

        if (string.IsNullOrWhiteSpace(organizationName) || organizationName.Trim().Length > 200)
        {
            throw new AuthException("organization_name_invalid", "The organisation name is required.", 400);
        }

        return User.NormalizeEmail(email);
    }

    private static AuthException InvalidCredentials() =>
        new("invalid_credentials", "The email or password is incorrect.", 401);

    private static string HashToken(string token) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

}
