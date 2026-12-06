using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExChart.Api.Contracts;
using ExChart.Domain.Persistence;
using ExChart.TestSupport;
using Xunit;

namespace ExChart.Api.Tests;

public sealed class DashboardStudioTests(ApiFixture fixture)
    : ApiTestBase(fixture)
{
    [Fact]
    public async Task GeneratedDashboardCarriesTheNumbersBehindEveryWidget()
    {
        var (client, _) = await RegisterAsync("dashvalues");
        using var importResponse = await client.SendAsync(ImportRequest(SalesCsv));
        var imported = await importResponse.Content.ReadFromJsonAsync<ImportResponse>();
        Assert.NotNull(imported);

        using var response = await client.GetAsync($"/api/v1/dashboards/{imported.DashboardId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dashboard = await response.Content.ReadFromJsonAsync<JsonElement>();

        var widgets = dashboard.GetProperty("sections").EnumerateArray()
            .SelectMany(s => s.GetProperty("widgets").EnumerateArray())
            .ToList();
        Assert.NotEmpty(widgets);
        Assert.All(widgets, w => Assert.True(w.GetProperty("values").GetArrayLength() > 0));

        var kpi = widgets.First(w =>
            w.GetProperty("dimensionKey").ValueKind == JsonValueKind.Null &&
            w.GetProperty("values").GetArrayLength() > 0);
        var metricKey = kpi.GetProperty("values")[0].GetProperty("metricKey").GetString();
        var kpiValue = kpi.GetProperty("values").EnumerateArray()
            .Where(v => v.GetProperty("metricKey").GetString() == metricKey)
            .Sum(v => v.GetProperty("value").GetDecimal());

        var breakdowns = widgets.Where(w =>
            w.GetProperty("dimensionKey").ValueKind != JsonValueKind.Null &&
            w.GetProperty("values").EnumerateArray()
                .Any(v => v.GetProperty("metricKey").GetString() == metricKey)).ToList();
        Assert.NotEmpty(breakdowns);

        var breakdownTotal = breakdowns[0].GetProperty("values").EnumerateArray()
            .Where(v => v.GetProperty("metricKey").GetString() == metricKey)
            .Sum(v => v.GetProperty("value").GetDecimal());

        Assert.Equal(kpiValue, breakdownTotal);
    }

    [Fact]
    public async Task EditingPublishingAndRestoringKeepsAVersionHistory()
    {
        var (client, _) = await RegisterAsync("dashboardstudio");
        using var importResponse = await client.SendAsync(ImportRequest(SalesCsv));
        var imported = await importResponse.Content.ReadFromJsonAsync<ImportResponse>();
        Assert.NotNull(imported);

        using var edited = await client.PatchAsJsonAsync(
            $"/api/v1/dashboards/{imported.DashboardId}",
            new { title = "Quarterly performance" });
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        var editedBody = await edited.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Quarterly performance", editedBody.GetProperty("title").GetString());
        Assert.Equal(2, editedBody.GetProperty("versionNumber").GetInt32());

        using var published = await client.PostAsync(
            $"/api/v1/dashboards/{imported.DashboardId}/publish", null);
        Assert.Equal(HttpStatusCode.OK, published.StatusCode);
        var publishedBody = await published.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Published", publishedBody.GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, publishedBody.GetProperty("publishedAt").ValueKind);
        Assert.Equal(3, publishedBody.GetProperty("versionNumber").GetInt32());

        using var revisions = await client.GetAsync(
            $"/api/v1/dashboards/{imported.DashboardId}/revisions");
        var revisionList = await revisions.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, revisionList.GetArrayLength());
        Assert.True(revisionList[0].GetProperty("isPublished").GetBoolean());
        Assert.Equal(3, revisionList[0].GetProperty("versionNumber").GetInt32());

        using var snapshot = await client.GetAsync(
            $"/api/v1/dashboards/{imported.DashboardId}/revisions/2");
        Assert.Equal(HttpStatusCode.OK, snapshot.StatusCode);
        var snapshotBody = await snapshot.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Quarterly performance", snapshotBody.GetProperty("title").GetString());

        using var restored = await client.PostAsync(
            $"/api/v1/dashboards/{imported.DashboardId}/revisions/2/restore", null);
        Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
        var restoredBody = await restored.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Quarterly performance", restoredBody.GetProperty("title").GetString());
        Assert.Equal(4, restoredBody.GetProperty("versionNumber").GetInt32());
    }

    [Fact]
    public async Task InvalidEditsAreRejectedAndViewersCannotEdit()
    {
        var (ownerClient, session) = await RegisterAsync("dashperm");
        using var importResponse = await ownerClient.SendAsync(ImportRequest(SalesCsv));
        var imported = await importResponse.Content.ReadFromJsonAsync<ImportResponse>();
        Assert.NotNull(imported);

        using var blank = await ownerClient.PatchAsJsonAsync(
            $"/api/v1/dashboards/{imported.DashboardId}",
            new { title = "   " });
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);

        var unknownSection = await ownerClient.PatchAsJsonAsync(
            $"/api/v1/dashboards/{imported.DashboardId}",
            new { sections = new[] { new { sectionId = Guid.NewGuid(), title = "Nope" } } });
        Assert.Equal(HttpStatusCode.NotFound, unknownSection.StatusCode);

        var (viewerEmail, _) = await AddMemberAsync(session.Organization.Id, OrganizationRole.Viewer);
        var viewer = await SignInAsync(viewerEmail);

        using var forbidden = await viewer.PatchAsJsonAsync(
            $"/api/v1/dashboards/{imported.DashboardId}",
            new { title = "Viewer edit" });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var publishForbidden = await viewer.PostAsync(
            $"/api/v1/dashboards/{imported.DashboardId}/publish", null);
        Assert.Equal(HttpStatusCode.Forbidden, publishForbidden.StatusCode);
    }
}
