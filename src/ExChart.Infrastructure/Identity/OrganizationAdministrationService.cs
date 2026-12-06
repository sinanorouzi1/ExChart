using System.Security.Cryptography;
using System.Text;
using ExChart.Domain.Persistence;
using ExChart.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ExChart.Infrastructure.Identity;

public sealed record MemberSummary(
    Guid UserId,
    string Email,
    string DisplayName,
    OrganizationRole Role,
    DateTimeOffset JoinedAt);

public sealed record InvitationSummary(
    Guid Id,
    string Email,
    OrganizationRole Role,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    bool IsPending);

public sealed class OrganizationAdministrationException(string code, string message, int statusCode)
    : Exception(message)
{
    public string Code { get; } = code;

    public int StatusCode { get; } = statusCode;
}

/// <summary>
/// Member and invitation management for an organisation. Authorisation (OrganizationManage policy)
/// is enforced by the API host; this service enforces invariants such as the last-owner rule.
/// </summary>
public sealed class OrganizationAdministrationService(
    ExChartDbContext db,
    TimeProvider time)
{
    private readonly TimeProvider _time = time;

    public async Task<IReadOnlyList<MemberSummary>> ListMembersAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        var members = await db.OrganizationMembers
            .IgnoreQueryFilters()
            .Include(m => m.User)
            .Where(m => m.OrganizationId == organizationId)
            .OrderBy(m => m.JoinedAt)
            .ToListAsync(cancellationToken);

        return members
            .Where(m => m.User is not null)
            .Select(m => new MemberSummary(
                m.UserId,
                m.User!.Email,
                m.User.DisplayName,
                m.Role,
                m.JoinedAt))
            .ToList();
    }

    public async Task<MemberSummary> AddMemberAsync(
        Guid organizationId,
        string email,
        OrganizationRole role,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new OrganizationAdministrationException("email_invalid", "A valid email is required.", 400);
        }

        var normalized = User.NormalizeEmail(email);
        var user = await db.Users.FirstOrDefaultAsync(
            u => u.NormalizedEmail == normalized, cancellationToken)
            ?? throw new OrganizationAdministrationException(
                "user_not_found",
                "No account exists for that email. Send an invitation instead.",
                404);

        if (!user.IsActive)
        {
            throw new OrganizationAdministrationException("account_inactive", "That account is not active.", 400);
        }

        var exists = await db.OrganizationMembers
            .IgnoreQueryFilters()
            .AnyAsync(
                m => m.OrganizationId == organizationId && m.UserId == user.Id,
                cancellationToken);
        if (exists)
        {
            throw new OrganizationAdministrationException(
                "already_member",
                "That user is already a member of this organisation.",
                409);
        }

        var now = _time.GetUtcNow();
        var member = new OrganizationMember
        {
            OrganizationId = organizationId,
            UserId = user.Id,
            Role = role,
            JoinedAt = now,
        };
        db.OrganizationMembers.Add(member);
        await db.SaveChangesAsync(cancellationToken);

        return new MemberSummary(user.Id, user.Email, user.DisplayName, role, now);
    }

    public async Task<MemberSummary> ChangeRoleAsync(
        Guid organizationId,
        Guid userId,
        OrganizationRole newRole,
        CancellationToken cancellationToken = default)
    {
        var member = await db.OrganizationMembers
            .IgnoreQueryFilters()
            .Include(m => m.User)
            .FirstOrDefaultAsync(
                m => m.OrganizationId == organizationId && m.UserId == userId,
                cancellationToken)
            ?? throw new OrganizationAdministrationException("member_not_found", "That user is not a member.", 404);

        if (member.Role == OrganizationRole.Owner && newRole != OrganizationRole.Owner)
        {
            var ownerCount = await db.OrganizationMembers
                .IgnoreQueryFilters()
                .CountAsync(
                    m => m.OrganizationId == organizationId && m.Role == OrganizationRole.Owner,
                    cancellationToken);
            if (ownerCount <= 1)
            {
                throw new OrganizationAdministrationException(
                    "last_owner",
                    "At least one owner must remain in the organisation.",
                    409);
            }
        }

        member.Role = newRole;
        await db.SaveChangesAsync(cancellationToken);

        return new MemberSummary(
            member.UserId,
            member.User!.Email,
            member.User.DisplayName,
            newRole,
            member.JoinedAt);
    }

    public async Task RemoveMemberAsync(
        Guid organizationId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var member = await db.OrganizationMembers
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                m => m.OrganizationId == organizationId && m.UserId == userId,
                cancellationToken)
            ?? throw new OrganizationAdministrationException("member_not_found", "That user is not a member.", 404);

        if (member.Role == OrganizationRole.Owner)
        {
            var ownerCount = await db.OrganizationMembers
                .IgnoreQueryFilters()
                .CountAsync(
                    m => m.OrganizationId == organizationId && m.Role == OrganizationRole.Owner,
                    cancellationToken);
            if (ownerCount <= 1)
            {
                throw new OrganizationAdministrationException(
                    "last_owner",
                    "The last owner cannot be removed from the organisation.",
                    409);
            }
        }

        db.OrganizationMembers.Remove(member);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Creates an invitation and returns both the summary and the plaintext token to send to the invitee.
    /// </summary>
    public async Task<(InvitationSummary Summary, string Token)> CreateInvitationWithTokenAsync(
        Guid organizationId,
        Guid createdByUserId,
        string email,
        OrganizationRole role,
        int validityDays,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@', StringComparison.Ordinal))
        {
            throw new OrganizationAdministrationException("email_invalid", "A valid email is required.", 400);
        }

        var now = _time.GetUtcNow();
        var normalized = User.NormalizeEmail(email);

        var pending = await db.OrganizationInvitations
            .IgnoreQueryFilters()
            .Where(i => i.OrganizationId == organizationId
                        && i.NormalizedEmail == normalized
                        && i.AcceptedAt == null
                        && i.RevokedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var existing in pending)
        {
            existing.RevokedAt = now;
        }

        var plaintext = Base64Url(RandomNumberGenerator.GetBytes(32));
        var invitation = OrganizationInvitation.Create(
            organizationId,
            email,
            role,
            createdByUserId,
            HashToken(plaintext),
            now,
            validityDays);

        db.OrganizationInvitations.Add(invitation);
        await db.SaveChangesAsync(cancellationToken);

        var summary = new InvitationSummary(
            invitation.Id,
            invitation.Email,
            invitation.Role,
            invitation.CreatedAt,
            invitation.ExpiresAt,
            true);

        return (summary, plaintext);
    }

    public async Task<IReadOnlyList<InvitationSummary>> ListInvitationsAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        var now = _time.GetUtcNow();
        var items = await db.OrganizationInvitations
            .IgnoreQueryFilters()
            .Where(i => i.OrganizationId == organizationId)
            .OrderByDescending(i => i.CreatedAt)
            .ToListAsync(cancellationToken);

        return items.Select(i => new InvitationSummary(
            i.Id,
            i.Email,
            i.Role,
            i.CreatedAt,
            i.ExpiresAt,
            i.IsPending(now))).ToList();
    }

    public async Task RevokeInvitationAsync(
        Guid organizationId,
        Guid invitationId,
        CancellationToken cancellationToken = default)
    {
        var invitation = await db.OrganizationInvitations
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                i => i.Id == invitationId && i.OrganizationId == organizationId,
                cancellationToken)
            ?? throw new OrganizationAdministrationException("invitation_not_found", "That invitation was not found.", 404);

        if (invitation.AcceptedAt is not null)
        {
            throw new OrganizationAdministrationException("invitation_accepted", "An accepted invitation cannot be revoked.", 409);
        }

        invitation.RevokedAt = _time.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<MemberSummary> AcceptInvitationAsync(
        Guid userId,
        string token,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new OrganizationAdministrationException("invitation_invalid", "An invitation token is required.", 400);
        }

        var now = _time.GetUtcNow();
        var hash = HashToken(token);
        var invitation = await db.OrganizationInvitations
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(i => i.TokenHash == hash, cancellationToken)
            ?? throw new OrganizationAdministrationException("invitation_invalid", "The invitation is not valid.", 404);

        if (!invitation.IsPending(now))
        {
            throw new OrganizationAdministrationException("invitation_expired", "The invitation has expired or was already used.", 410);
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new OrganizationAdministrationException("account_inactive", "This account is not active.", 401);

        if (!user.IsActive)
        {
            throw new OrganizationAdministrationException("account_inactive", "This account is not active.", 401);
        }

        if (!string.Equals(user.NormalizedEmail, invitation.NormalizedEmail, StringComparison.Ordinal))
        {
            throw new OrganizationAdministrationException(
                "invitation_email_mismatch",
                "This invitation was sent to a different email address.",
                403);
        }

        var exists = await db.OrganizationMembers
            .IgnoreQueryFilters()
            .AnyAsync(
                m => m.OrganizationId == invitation.OrganizationId && m.UserId == user.Id,
                cancellationToken);
        if (exists)
        {
            invitation.AcceptedAt = now;
            invitation.AcceptedByUserId = user.Id;
            await db.SaveChangesAsync(cancellationToken);
            throw new OrganizationAdministrationException("already_member", "You are already a member of this organisation.", 409);
        }

        var member = new OrganizationMember
        {
            OrganizationId = invitation.OrganizationId,
            UserId = user.Id,
            Role = invitation.Role,
            JoinedAt = now,
        };
        db.OrganizationMembers.Add(member);

        invitation.AcceptedAt = now;
        invitation.AcceptedByUserId = user.Id;

        await db.SaveChangesAsync(cancellationToken);

        return new MemberSummary(user.Id, user.Email, user.DisplayName, invitation.Role, now);
    }

    private static string HashToken(string token) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
