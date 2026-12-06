using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExChart.Api.Contracts;
using ExChart.Domain.Persistence;
using ExChart.TestSupport;
using Xunit;

namespace ExChart.Api.Tests;

public sealed class TenantDataApiTests(ApiFixture fixture)
    : ApiTestBase(fixture)
{
    [Fact]
    public async Task ImportPersistsAndServesTheDatasetAndGeneratedDashboard()
    {
        var (client, _) = await RegisterAsync("import");

        using var response = await client.SendAsync(ImportRequest(SalesCsv));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var imported = await response.Content.ReadFromJsonAsync<ImportResponse>();
        Assert.NotNull(imported);
        Assert.Equal(1, imported.VersionNumber);
        Assert.False(imported.ReusedExisting);

        using var dataset = await client.GetAsync($"/api/v1/datasets/{imported.DatasetId}");
        Assert.Equal(HttpStatusCode.OK, dataset.StatusCode);
        var datasetBody = await dataset.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, datasetBody.GetProperty("versions").GetArrayLength());
        Assert.Equal(6, datasetBody.GetProperty("versions")[0].GetProperty("rowCount").GetInt32());

        using var dashboard = await client.GetAsync($"/api/v1/dashboards/{imported.DashboardId}");
        Assert.Equal(HttpStatusCode.OK, dashboard.StatusCode);
        var dashboardBody = await dashboard.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Draft", dashboardBody.GetProperty("status").GetString());
        Assert.True(dashboardBody.GetProperty("sections").GetArrayLength() > 0);

        using var job = await client.GetAsync($"/api/v1/imports/{imported.ImportJobId}");
        Assert.Equal(HttpStatusCode.OK, job.StatusCode);
    }

    [Fact]
    public async Task AnotherOrganisationCannotReadTheDatasetOrDashboard()
    {
        var (ownerClient, _) = await RegisterAsync("tenant-one");
        using var importResponse = await ownerClient.SendAsync(ImportRequest(SalesCsv));
        var imported = await importResponse.Content.ReadFromJsonAsync<ImportResponse>();
        Assert.NotNull(imported);

        var (otherClient, _) = await RegisterAsync("tenant-two");

        using var foreignDataset = await otherClient.GetAsync($"/api/v1/datasets/{imported.DatasetId}");
        Assert.Equal(HttpStatusCode.NotFound, foreignDataset.StatusCode);

        using var foreignDashboard = await otherClient.GetAsync($"/api/v1/dashboards/{imported.DashboardId}");
        Assert.Equal(HttpStatusCode.NotFound, foreignDashboard.StatusCode);

        using var foreignJob = await otherClient.GetAsync($"/api/v1/imports/{imported.ImportJobId}");
        Assert.Equal(HttpStatusCode.NotFound, foreignJob.StatusCode);

        using var list = await otherClient.GetAsync("/api/v1/datasets");
        var datasets = await list.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, datasets.GetArrayLength());
    }

    [Fact]
    public async Task ViewerCannotImportEvenInTheirOwnOrganisation()
    {
        var (_, session) = await RegisterAsync("viewer-org");
        var (email, _) = await AddMemberAsync(session.Organization.Id, OrganizationRole.Viewer);
        var viewer = await SignInAsync(email);

        using var response = await viewer.SendAsync(ImportRequest(SalesCsv));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task RepeatedIdempotencyKeyReusesTheCompletedImport()
    {
        var (client, _) = await RegisterAsync("idempotent-api");
        var key = $"upload-{Guid.NewGuid():N}";

        using var first = await client.SendAsync(ImportRequest(SalesCsv, key));
        var firstImport = await first.Content.ReadFromJsonAsync<ImportResponse>();
        using var second = await client.SendAsync(ImportRequest(SalesCsv, key));
        var secondImport = await second.Content.ReadFromJsonAsync<ImportResponse>();

        Assert.NotNull(firstImport);
        Assert.NotNull(secondImport);
        Assert.False(firstImport.ReusedExisting);
        Assert.True(secondImport.ReusedExisting);
        Assert.Equal(firstImport.DatasetId, secondImport.DatasetId);
        Assert.Equal(firstImport.DatasetVersionId, secondImport.DatasetVersionId);
    }

    [Fact]
    public async Task ImportingIntoAnExistingDatasetCreatesTheNextVersion()
    {
        var (client, _) = await RegisterAsync("versioning");
        using var first = await client.SendAsync(ImportRequest(SalesCsv));
        var firstImport = await first.Content.ReadFromJsonAsync<ImportResponse>();
        Assert.NotNull(firstImport);

        using var second = await client.SendAsync(
            ImportRequest(SalesCsv, datasetId: firstImport.DatasetId));
        var secondImport = await second.Content.ReadFromJsonAsync<ImportResponse>();

        Assert.NotNull(secondImport);
        Assert.Equal(2, secondImport.VersionNumber);
        Assert.NotEqual(firstImport.DatasetVersionId, secondImport.DatasetVersionId);
    }

    [Fact]
    public async Task CreatingAndSwitchingOrganisationScopesDataToTheNewTenant()
    {
        var (client, firstSession) = await RegisterAsync("switch-first");

        using var created = await client.PostAsJsonAsync("/api/v1/organizations", new
        {
            name = "Second organisation",
            slug = NewSlug("second"),
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var secondSession = await created.Content.ReadFromJsonAsync<SessionResponse>();
        Assert.NotNull(secondSession);
        Assert.NotEqual(firstSession.Organization.Id, secondSession.Organization.Id);

        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", secondSession.AccessToken);

        using var datasets = await client.GetAsync("/api/v1/datasets");
        var body = await datasets.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, body.GetArrayLength());

        using var me = await client.GetAsync("/api/v1/auth/me");
        var meBody = await me.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(secondSession.Organization.Id.ToString(), meBody.GetProperty("organizationId").GetString());

        using var memberships = await client.GetAsync("/api/v1/organizations");
        var membershipsBody = await memberships.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, membershipsBody.GetArrayLength());
    }

    [Fact]
    public async Task ImportingWithAMalformedWorkbookReturnsUnprocessableEntity()
    {
        var (client, _) = await RegisterAsync("invalid-file");

        var content = new MultipartFormDataContent();
        content.Add(new StringContent("not a workbook"), "file", "broken.xlsx");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/imports")
        {
            Content = content,
        };

        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }
}
