using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExChart.Api.Contracts;
using ExChart.TestSupport;
using Xunit;

namespace ExChart.Api.Tests;

public sealed class AccountLifecycleTests(ApiFixture fixture)
    : ApiTestBase(fixture)
{
    [Fact]
    public async Task EmailVerificationConfirmsTheAddressAndTheTokenIsSingleUse()
    {
        var (client, session) = await RegisterAsync("verify");

        var before = await client.GetAsync("/api/v1/auth/me");
        var beforeBody = await before.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(beforeBody.GetProperty("emailVerified").GetBoolean());

        var token = Factory.Emails.LatestToken(session.User.Email, "Confirm your ExChart email");

        using var confirm = await Factory.CreateClient().PostAsJsonAsync(
            "/api/v1/auth/verify-email/confirm",
            new VerifyEmailRequest(token));
        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);

        var after = await client.GetAsync("/api/v1/auth/me");
        var afterBody = await after.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(afterBody.GetProperty("emailVerified").GetBoolean());

        using var replay = await Factory.CreateClient().PostAsJsonAsync(
            "/api/v1/auth/verify-email/confirm",
            new VerifyEmailRequest(token));
        Assert.Equal(HttpStatusCode.Gone, replay.StatusCode);
    }

    [Fact]
    public async Task PasswordResetChangesThePasswordAndRevokesExistingSessions()
    {
        var (_, session) = await RegisterAsync("reset");

        using var request = await Factory.CreateClient().PostAsJsonAsync(
            "/api/v1/auth/password-reset/request",
            new RequestPasswordResetRequest(session.User.Email));
        Assert.Equal(HttpStatusCode.Accepted, request.StatusCode);

        var token = Factory.Emails.LatestToken(session.User.Email, "Reset your ExChart password");

        using var confirm = await Factory.CreateClient().PostAsJsonAsync(
            "/api/v1/auth/password-reset/confirm",
            new ResetPasswordRequest(token, "Reset-Correct-Horse-9"));
        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);

        using var oldPassword = await Factory.CreateClient().PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email = session.User.Email, password = Password });
        Assert.Equal(HttpStatusCode.Unauthorized, oldPassword.StatusCode);

        using var newPassword = await Factory.CreateClient().PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email = session.User.Email, password = "Reset-Correct-Horse-9" });
        Assert.Equal(HttpStatusCode.OK, newPassword.StatusCode);

        using var refresh = await Factory.CreateClient().PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new RefreshRequest(session.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task PasswordResetRequestDoesNotRevealWhetherAnAccountExists()
    {
        Factory.Emails.Clear();

        var unknown = await Factory.CreateClient().PostAsJsonAsync(
            "/api/v1/auth/password-reset/request",
            new RequestPasswordResetRequest($"nobody-{Guid.NewGuid():N}@example.test"));

        Assert.Equal(HttpStatusCode.Accepted, unknown.StatusCode);
        Assert.Empty(Factory.Emails.Messages);
    }

    [Fact]
    public async Task AnExpiredOrUnknownResetTokenIsRejected()
    {
        using var unknown = await Factory.CreateClient().PostAsJsonAsync(
            "/api/v1/auth/password-reset/confirm",
            new ResetPasswordRequest("not-a-real-token", "Reset-Correct-Horse-9"));

        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        var problem = await unknown.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("token_invalid", problem.GetProperty("code").GetString());
    }
}
