using System.Security.Claims;
using ExChart.Api.Contracts;
using ExChart.Domain.Persistence;
using ExChart.Infrastructure.Identity;
using ExChart.Infrastructure.Tenancy;
using Microsoft.AspNetCore.RateLimiting;

namespace ExChart.Api.Endpoints;

public static class OrganizationEndpoints
{
    public static IEndpointRouteBuilder MapOrganizationEndpoints(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/organizations/{organizationId:guid}")
            .WithTags("Organizations")
            .RequireAuthorization(AuthPolicies.OrganizationManage);

        orgs.MapGet("/members", async (
            Guid organizationId,
            ClaimsPrincipal user,
            OrganizationAdministrationService admin,
            ITenantContext tenant,
            CancellationToken cancellationToken) =>
        {
            if (organizationId != tenant.OrganizationId)
            {
                return Results.Forbid();
            }

            var members = await admin.ListMembersAsync(organizationId, cancellationToken);
            return Results.Ok(members.Select(m => new
            {
                m.UserId,
                m.Email,
                m.DisplayName,
                Role = m.Role.ToString(),
                m.JoinedAt,
            }));
        });

        orgs.MapPost("/members", async (
            Guid organizationId,
            AddMemberRequest request,
            OrganizationAdministrationService admin,
            ITenantContext tenant,
            CancellationToken cancellationToken) =>
        {
            if (organizationId != tenant.OrganizationId)
            {
                return Results.Forbid();
            }

            try
            {
                var member = await admin.AddMemberAsync(
                    organizationId,
                    request.Email,
                    request.Role,
                    cancellationToken);
                return Results.Created(
                    $"/api/v1/organizations/{organizationId}/members",
                    new
                    {
                        member.UserId,
                        member.Email,
                        member.DisplayName,
                        Role = member.Role.ToString(),
                        member.JoinedAt,
                    });
            }
            catch (OrganizationAdministrationException ex)
            {
                return Results.Problem(
                    title: ex.Code,
                    detail: ex.Message,
                    statusCode: ex.StatusCode);
            }
        });

        orgs.MapPatch("/members/{userId:guid}", async (
            Guid organizationId,
            Guid userId,
            ChangeRoleRequest request,
            OrganizationAdministrationService admin,
            ITenantContext tenant,
            CancellationToken cancellationToken) =>
        {
            if (organizationId != tenant.OrganizationId)
            {
                return Results.Forbid();
            }

            try
            {
                var member = await admin.ChangeRoleAsync(
                    organizationId, userId, request.Role, cancellationToken);
                return Results.Ok(new
                {
                    member.UserId,
                    member.Email,
                    member.DisplayName,
                    Role = member.Role.ToString(),
                    member.JoinedAt,
                });
            }
            catch (OrganizationAdministrationException ex)
            {
                return Results.Problem(
                    title: ex.Code,
                    detail: ex.Message,
                    statusCode: ex.StatusCode);
            }
        });

        orgs.MapDelete("/members/{userId:guid}", async (
            Guid organizationId,
            Guid userId,
            OrganizationAdministrationService admin,
            ITenantContext tenant,
            CancellationToken cancellationToken) =>
        {
            if (organizationId != tenant.OrganizationId)
            {
                return Results.Forbid();
            }

            try
            {
                await admin.RemoveMemberAsync(organizationId, userId, cancellationToken);
                return Results.NoContent();
            }
            catch (OrganizationAdministrationException ex)
            {
                return Results.Problem(
                    title: ex.Code,
                    detail: ex.Message,
                    statusCode: ex.StatusCode);
            }
        });

        // Invitations
        orgs.MapGet("/invitations", async (
            Guid organizationId,
            OrganizationAdministrationService admin,
            ITenantContext tenant,
            CancellationToken cancellationToken) =>
        {
            if (organizationId != tenant.OrganizationId)
            {
                return Results.Forbid();
            }

            var items = await admin.ListInvitationsAsync(organizationId, cancellationToken);
            return Results.Ok(items.Select(i => new
            {
                i.Id,
                i.Email,
                Role = i.Role.ToString(),
                i.CreatedAt,
                i.ExpiresAt,
                i.IsPending,
            }));
        });

        orgs.MapPost("/invitations", async (
            Guid organizationId,
            CreateInvitationRequest request,
            ClaimsPrincipal user,
            OrganizationAdministrationService admin,
            ITenantContext tenant,
            CancellationToken cancellationToken) =>
        {
            if (organizationId != tenant.OrganizationId)
            {
                return Results.Forbid();
            }

            try
            {
                var (summary, token) = await admin.CreateInvitationWithTokenAsync(
                    organizationId,
                    CurrentUser.RequireUserId(user),
                    request.Email,
                    request.Role,
                    request.ValidityDays ?? 7,
                    cancellationToken);
                return Results.Created(
                    $"/api/v1/organizations/{organizationId}/invitations",
                    new
                    {
                        summary.Id,
                        summary.Email,
                        Role = summary.Role.ToString(),
                        summary.CreatedAt,
                        summary.ExpiresAt,
                        Token = token,
                    });
            }
            catch (OrganizationAdministrationException ex)
            {
                return Results.Problem(
                    title: ex.Code,
                    detail: ex.Message,
                    statusCode: ex.StatusCode);
            }
        });

        orgs.MapDelete("/invitations/{invitationId:guid}", async (
            Guid organizationId,
            Guid invitationId,
            OrganizationAdministrationService admin,
            ITenantContext tenant,
            CancellationToken cancellationToken) =>
        {
            if (organizationId != tenant.OrganizationId)
            {
                return Results.Forbid();
            }

            try
            {
                await admin.RevokeInvitationAsync(organizationId, invitationId, cancellationToken);
                return Results.NoContent();
            }
            catch (OrganizationAdministrationException ex)
            {
                return Results.Problem(
                    title: ex.Code,
                    detail: ex.Message,
                    statusCode: ex.StatusCode);
            }
        });

        // Accept invitation (authenticated, no org context required)
        var invitations = app.MapGroup("/api/v1/invitations")
            .WithTags("Invitations")
            .RequireAuthorization();

        invitations.MapPost("/accept", async (
            AcceptInvitationRequest request,
            ClaimsPrincipal user,
            OrganizationAdministrationService admin,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var member = await admin.AcceptInvitationAsync(
                    CurrentUser.RequireUserId(user),
                    request.Token,
                    cancellationToken);
                return Results.Ok(new
                {
                    member.UserId,
                    member.Email,
                    member.DisplayName,
                    Role = member.Role.ToString(),
                    member.JoinedAt,
                    OrganizationId = (Guid?)null,
                });
            }
            catch (OrganizationAdministrationException ex)
            {
                return Results.Problem(
                    title: ex.Code,
                    detail: ex.Message,
                    statusCode: ex.StatusCode);
            }
        });

        return app;
    }
}

public sealed record AddMemberRequest(string Email, OrganizationRole Role);

public sealed record ChangeRoleRequest(OrganizationRole Role);

public sealed record CreateInvitationRequest(string Email, OrganizationRole Role, int? ValidityDays);

public sealed record AcceptInvitationRequest(string Token);
