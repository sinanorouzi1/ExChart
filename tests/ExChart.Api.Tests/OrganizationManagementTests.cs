using System.Net;
using System.Net.Http.Json;
using ExChart.Api.Contracts;
using ExChart.Domain.Persistence;
using ExChart.Infrastructure.Identity;
using ExChart.Api.Endpoints;
using ExChart.TestSupport;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ExChart.Api.Tests;

public sealed class OrganizationManagementTests(ApiFixture fixture)
    : ApiTestBase(fixture)
{
    [Fact]
    public async Task OwnerCanListAndManageMembers()
    {
        var (ownerClient, ownerSession) = await RegisterAsync("orgmgmt");

        // Create a second account to add as a member.
        var (memberClient, memberSession) = await RegisterAsync("orgmgmtmember");
        await using var db = Database.CreateContext(ownerSession.Organization.Id);
        // Remove the auto-created membership's organisation? keep; we add to owner's org via email.
        _ = db;

        // Add the second user to the owner's organisation.
        using var addResponse = await ownerClient.PostAsJsonAsync(
            $"/api/v1/organizations/{ownerSession.Organization.Id}/members",
            new AddMemberRequest(memberSession.User.Email, OrganizationRole.Analyst));
        Assert.Equal(HttpStatusCode.Created, addResponse.StatusCode);

        // List members.
        using var listResponse = await ownerClient.GetAsync(
            $"/api/v1/organizations/{ownerSession.Organization.Id}/members");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var members = await listResponse.Content.ReadFromJsonAsync<JsonElement[]>();
        Assert.NotNull(members);
        Assert.Contains(members!, m => m.GetProperty("email").GetString() == memberSession.User.Email);

        // Change role.
        using var patchResponse = await ownerClient.PatchAsJsonAsync(
            $"/api/v1/organizations/{ownerSession.Organization.Id}/members/{memberSession.User.Id}",
            new ChangeRoleRequest(OrganizationRole.Viewer));
        Assert.Equal(HttpStatusCode.OK, patchResponse.StatusCode);

        // Remove.
        using var deleteResponse = await ownerClient.DeleteAsync(
            $"/api/v1/organizations/{ownerSession.Organization.Id}/members/{memberSession.User.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
    }

    [Fact]
    public async Task LastOwnerCannotBeRemoved()
    {
        var (ownerClient, ownerSession) = await RegisterAsync("lastowner");

        using var deleteResponse = await ownerClient.DeleteAsync(
            $"/api/v1/organizations/{ownerSession.Organization.Id}/members/{ownerSession.User.Id}");
        Assert.Equal(HttpStatusCode.Conflict, deleteResponse.StatusCode);
    }

    [Fact]
    public async Task NonAdministratorCannotManageMembers()
    {
        var (ownerClient, ownerSession) = await RegisterAsync("nonadmin");

        var (viewerClient, viewerSession) = await RegisterAsync("nonadminviewer");
        await ownerClient.PostAsJsonAsync(
            $"/api/v1/organizations/{ownerSession.Organization.Id}/members",
            new AddMemberRequest(viewerSession.User.Email, OrganizationRole.Viewer));

        // Sign in as the viewer (still in their own org by default). Switch to owner's org is not
        // possible without OrganizationManage; instead call with viewer's token against owner's org.
        using var response = await viewerClient.GetAsync(
            $"/api/v1/organizations/{ownerSession.Organization.Id}/members");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task InvitationCanBeCreatedAndAccepted()
    {
        var (ownerClient, ownerSession) = await RegisterAsync("invite");

        using var createResponse = await ownerClient.PostAsJsonAsync(
            $"/api/v1/organizations/{ownerSession.Organization.Id}/invitations",
            new CreateInvitationRequest("invitee@example.test", OrganizationRole.Analyst, 7));
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var token = created.GetProperty("token").GetString();
        Assert.False(string.IsNullOrWhiteSpace(token));

        // Register the invitee account.
        var inviteeClient = Factory.CreateClient();
        using var registerResponse = await inviteeClient.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = "invitee@example.test",
            displayName = "Invitee",
            password = Password,
            organizationName = "InviteeOrg",
            organizationSlug = NewSlug("invitee"),
        });
        Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);
        var inviteeSession = await registerResponse.Content.ReadFromJsonAsync<SessionResponse>();
        Assert.NotNull(inviteeSession);
        inviteeClient.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", inviteeSession!.AccessToken);

        using var acceptResponse = await inviteeClient.PostAsJsonAsync(
            "/api/v1/invitations/accept",
            new AcceptInvitationRequest(token!));
        Assert.Equal(HttpStatusCode.OK, acceptResponse.StatusCode);
    }

    [Fact]
    public async Task PasswordChangeRevokesExistingSessions()
    {
        var (client, session) = await RegisterAsync("pwchange");

        using var changeResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/change-password",
            new ChangePasswordRequest(Password, "New-Correct-Horse-9"));
        Assert.Equal(HttpStatusCode.NoContent, changeResponse.StatusCode);

        using var refreshResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new RefreshRequest(session.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, refreshResponse.StatusCode);
    }
}
