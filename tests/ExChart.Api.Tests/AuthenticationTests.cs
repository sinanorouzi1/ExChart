using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExChart.Api.Contracts;
using ExChart.TestSupport;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ExChart.Api.Tests;

public sealed class AuthenticationTests(ApiFixture fixture)
    : ApiTestBase(fixture)
{
    [Fact]
    public async Task RegisterCreatesAnOwnerSessionAndMeReturnsTheTenant()
    {
        var (client, session) = await RegisterAsync("register");

        Assert.Equal("Owner", session.Role);
        Assert.Equal("Owner", session.Organization.Role);
        Assert.False(string.IsNullOrWhiteSpace(session.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(session.RefreshToken));
        Assert.True(session.AccessTokenExpiresAt > DateTimeOffset.UtcNow);

        var me = await client.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var body = await me.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(session.Organization.Id.ToString(), body.GetProperty("organizationId").GetString());
        Assert.Equal("Owner", body.GetProperty("role").GetString());
    }

    [Fact]
    public async Task LoginLocksTheAccountAfterRepeatedFailures()
    {
        var (_, session) = await RegisterAsync("lockout");
        var email = session.User.Email;

        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var response = await Factory.CreateClient().PostAsJsonAsync(
                "/api/v1/auth/login",
                new { email, password = "wrong-password-value" });
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        using var locked = await Factory.CreateClient().PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email, password = "wrong-password-value" });
        Assert.Equal((HttpStatusCode)423, locked.StatusCode);

        var problem = await locked.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("account_locked", problem.GetProperty("code").GetString());

        using var correct = await Factory.CreateClient().PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email, password = Password });
        Assert.Equal((HttpStatusCode)423, correct.StatusCode);
    }

    [Fact]
    public async Task RefreshRotatesAndReusingTheOldTokenRevokesTheSession()
    {
        var (client, session) = await RegisterAsync("rotate");

        using var refreshed = await client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new { refreshToken = session.RefreshToken });
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var rotated = await refreshed.Content.ReadFromJsonAsync<SessionResponse>();
        Assert.NotNull(rotated);
        Assert.NotEqual(session.RefreshToken, rotated.RefreshToken);

        using var replay = await client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new { refreshToken = session.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        var problem = await replay.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("refresh_reused", problem.GetProperty("code").GetString());

        using var afterReuse = await client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new { refreshToken = rotated.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, afterReuse.StatusCode);
    }

    [Fact]
    public async Task LogoutRevokesTheRefreshToken()
    {
        var (client, session) = await RegisterAsync("logout");

        using var logout = await client.PostAsJsonAsync(
            "/api/v1/auth/logout",
            new { refreshToken = session.RefreshToken });
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        using var refresh = await client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new { refreshToken = session.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task AnonymousRequestsCannotReadTenantData()
    {
        using var response = await Factory.CreateClient().GetAsync("/api/v1/datasets");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task RefreshTokensAreStoredHashedNotInPlaintext()
    {
        var (_, session) = await RegisterAsync("hashing");

        await using var db = Database.CreateContext(Guid.Empty);
        var stored = await db.RefreshTokens.SingleAsync(t => t.UserId == session.User.Id);

        Assert.NotEqual(session.RefreshToken, stored.TokenHash);
        // Base64 of a 32-byte SHA-256 digest.
        Assert.Equal(44, stored.TokenHash.Length);
        Assert.Null(stored.RevokedAt);
        Assert.True(stored.ExpiresAt > DateTimeOffset.UtcNow);
    }
}
