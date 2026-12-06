using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ExChart.Api.Contracts;
using ExChart.Domain.Persistence;
using ExChart.Infrastructure.Identity;
using ExChart.TestSupport;
using Xunit;

namespace ExChart.Api.Tests;

[Collection(ApiCollectionDefinition.Name)]
public abstract class ApiTestBase(ApiFixture fixture)
{
    protected const string Password = "Correct-Horse-Battery-9";

    protected const string SalesCsv = """
        Date,Region,Product,Units,SalesAmount,CostAmount,CustomerID
        2024-01-05,North,Alpha,2,"$1,200.00","$700.00",C-001
        2024-01-18,South,Alpha,1,$600.00,$400.00,C-002
        2024-02-02,North,Beta,3,"$1,500.00","$900.00",C-001
        2024-02-20,South,Beta,2,"$800.00","$500.00",C-003
        2024-03-11,North,Alpha,1,"$900.00","$450.00",C-002
        2024-03-25,East,Gamma,4,"$2,000.00","$1,100.00",C-004
        """;

    protected PostgresDatabaseFixture Database { get; } = fixture.Database;

    protected ApiFactory Factory { get; } = fixture.Factory;

    protected static string NewSlug(string prefix) => $"{prefix}-{Guid.NewGuid():N}"[..20];

    protected async Task<(HttpClient Client, SessionResponse Session)> RegisterAsync(
        string prefix,
        string? organizationSlug = null)
    {
        var client = Factory.CreateClient();
        var slug = organizationSlug ?? NewSlug(prefix);
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = $"{slug}@example.test",
            displayName = prefix,
            password = Password,
            organizationName = prefix,
            organizationSlug = slug,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var session = await response.Content.ReadFromJsonAsync<SessionResponse>();
        Assert.NotNull(session);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session.AccessToken);
        return (client, session);
    }

    protected async Task<(string Email, Guid UserId)> AddMemberAsync(
        Guid organizationId,
        OrganizationRole role)
    {
        var email = $"member-{Guid.NewGuid():N}@example.test";
        var now = DateTimeOffset.UtcNow;
        var user = User.Create(email, "Test member", new PasswordHasher().Hash(Password), now);
        user.PasswordChangedAt = now;

        await using var db = Database.CreateContext(organizationId);
        db.Users.Add(user);
        db.OrganizationMembers.Add(new OrganizationMember
        {
            OrganizationId = organizationId,
            UserId = user.Id,
            Role = role,
            JoinedAt = now,
        });
        await db.SaveChangesAsync();

        return (email, user.Id);
    }

    protected async Task<HttpClient> SignInAsync(string email, string password = Password)
    {
        var client = Factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email,
            password,
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var session = await response.Content.ReadFromJsonAsync<SessionResponse>();
        Assert.NotNull(session);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session.AccessToken);
        return client;
    }

    protected static HttpRequestMessage ImportRequest(
        string csv,
        string? idempotencyKey = null,
        Guid? datasetId = null)
    {
        var content = new MultipartFormDataContent();
        content.Add(new StringContent(csv), "file", "sales.csv");
        if (datasetId is { } id)
        {
            content.Add(new StringContent(id.ToString()), "datasetId");
        }

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/imports")
        {
            Content = content,
        };

        if (idempotencyKey is not null)
        {
            request.Headers.Add("Idempotency-Key", idempotencyKey);
        }

        return request;
    }
}
