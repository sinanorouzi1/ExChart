using System.Security.Claims;
using ExChart.Api.Contracts;
using ExChart.Infrastructure.Identity;
using Microsoft.AspNetCore.RateLimiting;

namespace ExChart.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/v1/auth")
            .WithTags("Authentication")
            .RequireRateLimiting("auth");

        auth.MapPost("/register", async (
            RegisterRequest request,
            AuthService authService,
            AccountLifecycleService lifecycle,
            CancellationToken cancellationToken) =>
        {
            var session = await authService.RegisterAsync(
                request.Email,
                request.DisplayName,
                request.Password,
                request.OrganizationName,
                request.OrganizationSlug,
                cancellationToken);

            await lifecycle.SendEmailVerificationAsync(session.User.Id, cancellationToken);

            return Results.Created("/api/v1/auth/me", SessionResponse.From(session));
        }).AllowAnonymous();

        auth.MapPost("/login", async (
            LoginRequest request,
            AuthService authService,
            CancellationToken cancellationToken) =>
        {
            var session = await authService.LoginAsync(
                request.Email, request.Password, request.OrganizationId, cancellationToken);
            return Results.Ok(SessionResponse.From(session));
        }).AllowAnonymous();

        auth.MapPost("/refresh", async (
            RefreshRequest request,
            AuthService authService,
            CancellationToken cancellationToken) =>
        {
            var session = await authService.RefreshAsync(request.RefreshToken, cancellationToken);
            return Results.Ok(SessionResponse.From(session));
        }).AllowAnonymous();

        auth.MapPost("/logout", async (
            RefreshRequest request,
            AuthService authService,
            CancellationToken cancellationToken) =>
        {
            await authService.LogoutAsync(request.RefreshToken, cancellationToken);
            return Results.NoContent();
        }).AllowAnonymous();

        auth.MapGet("/me", async (
            ClaimsPrincipal user,
            AuthService authService,
            CancellationToken cancellationToken) => Results.Ok(new
        {
            id = CurrentUser.RequireUserId(user),
            email = user.FindFirst("email")?.Value,
            displayName = user.FindFirst("name")?.Value,
            organizationId = user.FindFirst("org")?.Value,
            role = user.FindFirst("role")?.Value,
            sessionId = user.FindFirst("sid")?.Value,
            emailVerified = await authService.IsEmailVerifiedAsync(
                CurrentUser.RequireUserId(user), cancellationToken),
        })).RequireAuthorization();

        auth.MapPost("/verify-email/request", async (
            ClaimsPrincipal user,
            AccountLifecycleService lifecycle,
            CancellationToken cancellationToken) =>
        {
            await lifecycle.SendEmailVerificationAsync(
                CurrentUser.RequireUserId(user), cancellationToken);
            return Results.Accepted();
        }).RequireAuthorization();

        auth.MapPost("/verify-email/confirm", async (
            VerifyEmailRequest request,
            AccountLifecycleService lifecycle,
            CancellationToken cancellationToken) =>
        {
            await lifecycle.VerifyEmailAsync(request.Token, cancellationToken);
            return Results.NoContent();
        }).AllowAnonymous();

        auth.MapPost("/password-reset/request", async (
            RequestPasswordResetRequest request,
            AccountLifecycleService lifecycle,
            CancellationToken cancellationToken) =>
        {
            await lifecycle.RequestPasswordResetAsync(request.Email, cancellationToken);
            // Always the same response: the endpoint must not reveal whether an account exists.
            return Results.Accepted();
        }).AllowAnonymous();

        auth.MapPost("/password-reset/confirm", async (
            ResetPasswordRequest request,
            AccountLifecycleService lifecycle,
            CancellationToken cancellationToken) =>
        {
            await lifecycle.ResetPasswordAsync(request.Token, request.NewPassword, cancellationToken);
            return Results.NoContent();
        }).AllowAnonymous();

        auth.MapPost("/change-password", async (
            ChangePasswordRequest request,
            ClaimsPrincipal user,
            AuthService authService,
            CancellationToken cancellationToken) =>
        {
            await authService.ChangePasswordAsync(
                CurrentUser.RequireUserId(user),
                request.CurrentPassword,
                request.NewPassword,
                cancellationToken);
            return Results.NoContent();
        }).RequireAuthorization();

        auth.MapPost("/switch-organization", async (
            SwitchOrganizationRequest request,
            ClaimsPrincipal user,
            AuthService authService,
            CancellationToken cancellationToken) =>
        {
            var session = await authService.SwitchOrganizationAsync(
                CurrentUser.RequireUserId(user), request.OrganizationId, cancellationToken);
            return Results.Ok(SessionResponse.From(session));
        }).RequireAuthorization();

        var organizations = app.MapGroup("/api/v1/organizations")
            .WithTags("Organizations")
            .RequireAuthorization();

        organizations.MapGet("/", async (
            ClaimsPrincipal user,
            AuthService authService,
            CancellationToken cancellationToken) =>
        {
            var memberships = await authService.ListMembershipsAsync(
                CurrentUser.RequireUserId(user), cancellationToken);
            return Results.Ok(memberships.Select(OrganizationMembershipResponse.From));
        });

        organizations.MapPost("/", async (
            CreateOrganizationRequest request,
            ClaimsPrincipal user,
            AuthService authService,
            CancellationToken cancellationToken) =>
        {
            var session = await authService.CreateOrganizationAsync(
                CurrentUser.RequireUserId(user), request.Name, request.Slug, cancellationToken);
            return Results.Created("/api/v1/auth/me", SessionResponse.From(session));
        });

        return app;
    }
}

internal static class CurrentUser
{
    public static Guid RequireUserId(ClaimsPrincipal user)
    {
        var subject = user.FindFirst("sub")?.Value;
        if (!Guid.TryParse(subject, out var userId) || userId == Guid.Empty)
        {
            throw new AuthException("token_invalid", "The access token is not valid. Sign in again.", 401);
        }

        return userId;
    }
}
