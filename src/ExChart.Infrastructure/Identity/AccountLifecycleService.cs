using System.Security.Cryptography;
using System.Text;
using ExChart.Domain.Persistence;
using ExChart.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ExChart.Infrastructure.Identity;

/// <summary>
/// Email verification and password reset. Both flows use single-use, hashed, expiring tokens; a
/// password reset also revokes every refresh token so an attacker with a stolen session loses it.
/// </summary>
public sealed class AccountLifecycleService(
    ExChartDbContext db,
    IEmailSender email,
    PasswordHasher hasher,
    IOptions<AppOptions> options,
    TimeProvider time)
{
    private readonly AppOptions _options = options.Value;

    public async Task SendEmailVerificationAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new AuthException("account_inactive", "This account is not active.", 401);

        if (user.EmailVerifiedAt is not null)
        {
            return;
        }

        var now = time.GetUtcNow();
        await RetireTokensAsync(user.Id, IdentityTokenPurpose.EmailVerification, now, cancellationToken);

        var (token, plaintext) = CreateToken(
            user.Id,
            IdentityTokenPurpose.EmailVerification,
            now,
            now.AddHours(_options.EmailVerificationHours));

        db.IdentityTokens.Add(token);
        await db.SaveChangesAsync(cancellationToken);

        var link = $"{_options.PublicUrl.TrimEnd('/')}/verify-email?token={Uri.EscapeDataString(plaintext)}";
        await email.SendAsync(
            new EmailMessage(
                user.Email,
                "Confirm your ExChart email address",
                $"Confirm your email address within {_options.EmailVerificationHours} hours: {link}"),
            cancellationToken);
    }

    public async Task VerifyEmailAsync(
        string token,
        CancellationToken cancellationToken = default)
    {
        var record = await FindUsableTokenAsync(token, IdentityTokenPurpose.EmailVerification, cancellationToken);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == record.UserId, cancellationToken)
            ?? throw new AuthException("token_invalid", "The verification link is not valid.", 400);

        var now = time.GetUtcNow();
        user.EmailVerifiedAt = now;
        record.ConsumedAt = now;

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Always completes without revealing whether the address exists. A reset link is sent only to an
    /// active account; the API returns the same response either way.
    /// </summary>
    public async Task RequestPasswordResetAsync(
        string emailAddress,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(emailAddress))
        {
            return;
        }

        var normalized = User.NormalizeEmail(emailAddress);
        var user = await db.Users.FirstOrDefaultAsync(
            u => u.NormalizedEmail == normalized && u.IsActive, cancellationToken);
        if (user is null)
        {
            return;
        }

        var now = time.GetUtcNow();
        await RetireTokensAsync(user.Id, IdentityTokenPurpose.PasswordReset, now, cancellationToken);

        var (token, plaintext) = CreateToken(
            user.Id,
            IdentityTokenPurpose.PasswordReset,
            now,
            now.AddMinutes(_options.PasswordResetMinutes));

        db.IdentityTokens.Add(token);
        await db.SaveChangesAsync(cancellationToken);

        var link = $"{_options.PublicUrl.TrimEnd('/')}/reset-password?token={Uri.EscapeDataString(plaintext)}";
        await email.SendAsync(
            new EmailMessage(
                user.Email,
                "Reset your ExChart password",
                $"Reset your password within {_options.PasswordResetMinutes} minutes: {link} " +
                "If you did not request this, no action is needed."),
            cancellationToken);
    }

    public async Task ResetPasswordAsync(
        string token,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        if (newPassword.Length is < PasswordHasher.MinimumPasswordLength or > PasswordHasher.MaximumPasswordLength)
        {
            throw new AuthException(
                "password_invalid",
                $"The password must be {PasswordHasher.MinimumPasswordLength}-{PasswordHasher.MaximumPasswordLength} characters.",
                400);
        }

        var record = await FindUsableTokenAsync(token, IdentityTokenPurpose.PasswordReset, cancellationToken);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == record.UserId, cancellationToken)
            ?? throw new AuthException("token_invalid", "The reset link is not valid.", 400);

        var now = time.GetUtcNow();
        user.PasswordHash = hasher.Hash(newPassword);
        user.PasswordChangedAt = now;
        user.FailedLoginCount = 0;
        user.LockoutEnd = null;
        record.ConsumedAt = now;

        // A reset invalidates every other outstanding reset link and every existing session.
        await RetireTokensAsync(user.Id, IdentityTokenPurpose.PasswordReset, now, cancellationToken);
        await db.RefreshTokens
            .Where(t => t.UserId == user.Id && t.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(t => t.RevokedAt, now),
                cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<IdentityToken> FindUsableTokenAsync(
        string token,
        IdentityTokenPurpose purpose,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new AuthException("token_invalid", "A token is required.", 400);
        }

        var hash = HashToken(token);
        var record = await db.IdentityTokens.FirstOrDefaultAsync(
            t => t.TokenHash == hash && t.Purpose == purpose, cancellationToken)
            ?? throw new AuthException("token_invalid", "The link is not valid.", 400);

        if (!record.IsUsable(time.GetUtcNow()))
        {
            throw new AuthException(
                "token_expired",
                "The link has expired or was already used. Request a new one.",
                410);
        }

        return record;
    }

    private Task<int> RetireTokensAsync(
        Guid userId,
        IdentityTokenPurpose purpose,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        db.IdentityTokens
            .Where(t => t.UserId == userId && t.Purpose == purpose && t.ConsumedAt == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(t => t.ConsumedAt, now),
                cancellationToken);

    private static (IdentityToken Token, string Plaintext) CreateToken(
        Guid userId,
        IdentityTokenPurpose purpose,
        DateTimeOffset now,
        DateTimeOffset expiresAt)
    {
        var plaintext = Base64Url(RandomNumberGenerator.GetBytes(32));
        var token = new IdentityToken
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            Purpose = purpose,
            TokenHash = HashToken(plaintext),
            CreatedAt = now,
            ExpiresAt = expiresAt,
        };

        return (token, plaintext);
    }

    private static string HashToken(string token) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
