namespace ExChart.Domain.Persistence;

/// <summary>
/// A pending invitation to join an organisation. The plaintext token is never stored; only its
/// SHA-256 hash. Invitations are tenant-scoped so they are filtered by the active organisation.
/// </summary>
public sealed class OrganizationInvitation : ITenantEntity
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public string Email { get; set; } = string.Empty;

    public string NormalizedEmail { get; set; } = string.Empty;

    public OrganizationRole Role { get; set; }

    /// <summary>Base64 SHA-256 of the opaque invitation token.</summary>
    public string TokenHash { get; set; } = string.Empty;

    public Guid CreatedByUserId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? AcceptedAt { get; set; }

    public Guid? AcceptedByUserId { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    public bool IsPending(DateTimeOffset now) =>
        AcceptedAt is null && RevokedAt is null && ExpiresAt > now;

    public static OrganizationInvitation Create(
        Guid organizationId,
        string email,
        OrganizationRole role,
        Guid createdByUserId,
        string tokenHash,
        DateTimeOffset now,
        int validityDays)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentOutOfRangeException.ThrowIfLessThan(validityDays, 1, nameof(validityDays));

        return new OrganizationInvitation
        {
            Id = Guid.CreateVersion7(),
            OrganizationId = organizationId,
            Email = email.Trim(),
            NormalizedEmail = User.NormalizeEmail(email),
            Role = role,
            TokenHash = tokenHash,
            CreatedByUserId = createdByUserId,
            CreatedAt = now,
            ExpiresAt = now.AddDays(validityDays),
        };
    }
}
