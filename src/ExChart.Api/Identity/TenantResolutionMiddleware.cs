using ExChart.Infrastructure.Identity;
using ExChart.Infrastructure.Persistence;
using ExChart.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace ExChart.Api.Identity;

/// <summary>
/// Resolves the tenant for an authenticated request from the validated token's organisation claim,
/// then re-checks membership in the database so a removed member or a forged claim cannot read or
/// write another organisation's data. The organisation is never read from a request body or query.
/// </summary>
public sealed class TenantResolutionMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, TenantContext tenant, ExChartDbContext db)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(tenant);
        ArgumentNullException.ThrowIfNull(db);

        if (context.User.Identity?.IsAuthenticated == true)
        {
            var organizationClaim = context.User.FindFirst("org")?.Value;
            var subjectClaim = context.User.FindFirst("sub")?.Value;

            if (!Guid.TryParse(organizationClaim, out var organizationId)
                || organizationId == Guid.Empty
                || !Guid.TryParse(subjectClaim, out var userId))
            {
                await WriteProblemAsync(
                    context,
                    StatusCodes.Status403Forbidden,
                    "organization_missing",
                    "The access token does not identify an organisation. Sign in again.");
                return;
            }

            var isMember = await db.OrganizationMembers
                .IgnoreQueryFilters()
                .AnyAsync(
                    m => m.UserId == userId && m.OrganizationId == organizationId,
                    context.RequestAborted);

            if (!isMember)
            {
                await WriteProblemAsync(
                    context,
                    StatusCodes.Status403Forbidden,
                    "not_a_member",
                    "You are not a member of this organisation.");
                return;
            }

            tenant.OrganizationId = organizationId;
        }

        await next(context);
    }

    private static Task WriteProblemAsync(
        HttpContext context,
        int statusCode,
        string code,
        string detail)
    {
        context.Response.StatusCode = statusCode;
        return context.Response.WriteAsJsonAsync(new
        {
            type = "https://tools.ietf.org/html/rfc9110#section-15.5.4",
            title = "Request rejected",
            status = statusCode,
            detail,
            code,
        });
    }
}
