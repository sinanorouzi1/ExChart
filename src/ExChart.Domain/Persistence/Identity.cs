namespace ExChart.Domain.Persistence;

public sealed class User
{
    public Guid Id { get; set; }

    public string Email { get; set; } = string.Empty;

    /// <summary>Lower-cased email used for uniqueness; emails are never compared case-sensitively.</summary>
    public string NormalizedEmail { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Password hash produced by the identity layer. Never a plain password.</summary>
    public string PasswordHash { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public int FailedLoginCount { get; set; }

    public DateTimeOffset? LockoutEnd { get; set; }

    public DateTimeOffset PasswordChangedAt { get; set; }

    /// <summary>Set when the address is confirmed through a single-use token.</summary>
    public DateTimeOffset? EmailVerifiedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public List<OrganizationMember> Memberships { get; set; } = [];

    public static User Create(string email, string displayName, string passwordHash, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);

        return new User
        {
            Id = Guid.CreateVersion7(),
            Email = email.Trim(),
            NormalizedEmail = NormalizeEmail(email),
            DisplayName = displayName.Trim(),
            PasswordHash = passwordHash,
            IsActive = true,
            CreatedAt = now,
        };
    }

    public static string NormalizeEmail(string email) => email.Trim().ToUpperInvariant();
}

public sealed class Organization
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>URL-safe unique handle, lower case.</summary>
    public string Slug { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public List<OrganizationMember> Members { get; set; } = [];

    public static Organization Create(string name, string slug, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(slug);

        var normalized = slug.Trim().ToLowerInvariant();
        if (normalized.Length is < 2 or > 64 || normalized.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-'))
        {
            throw new ArgumentException("Slug must be 2-64 characters of letters, digits or hyphens.", nameof(slug));
        }

        return new Organization
        {
            Id = Guid.CreateVersion7(),
            Name = name.Trim(),
            Slug = normalized,
            CreatedAt = now,
        };
    }
}

/// <summary>
/// One rotation of a refresh token. Tokens are stored hashed; the plaintext exists only in the
/// response to the client. A session is the chain of rotations sharing <see cref="SessionId"/>.
/// This table is deliberately not tenant-filtered: the refresh endpoint has no resolved tenant and
/// must find the token before it can prove which organisation the session belongs to.
/// </summary>
public sealed class RefreshToken
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid SessionId { get; set; }

    /// <summary>Base64 SHA-256 of the opaque token. The token itself is never stored.</summary>
    public string TokenHash { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    public Guid? ReplacedByTokenId { get; set; }
}

public enum IdentityTokenPurpose
{
    EmailVerification = 0,
    PasswordReset = 1,
}

/// <summary>
/// A single-use, hashed token for email verification or password reset. Tokens are deliberately
/// not tenant-scoped: both flows start before an organisation is resolved.
/// </summary>
public sealed class IdentityToken
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public IdentityTokenPurpose Purpose { get; set; }

    /// <summary>Base64 SHA-256 of the opaque token. The plaintext is only ever sent to the user.</summary>
    public string TokenHash { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? ConsumedAt { get; set; }

    public bool IsUsable(DateTimeOffset now) => ConsumedAt is null && ExpiresAt > now;
}

public enum OrganizationRole
{
    Owner = 0,
    Administrator,
    DataAdministrator,
    Analyst,
    DashboardEditor,
    Viewer,
}

public sealed class OrganizationMember : ITenantEntity
{
    public Guid OrganizationId { get; set; }

    public Guid UserId { get; set; }

    public OrganizationRole Role { get; set; }

    public DateTimeOffset JoinedAt { get; set; }

    public Organization? Organization { get; set; }

    public User? User { get; set; }
}
