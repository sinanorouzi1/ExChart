using System.Text;
using ExChart.Analytics;
using ExChart.Analytics.Ingestion;
using ExChart.Domain.Dashboards;
using ExChart.Domain.Persistence;
using ExChart.Infrastructure.Importing;
using ExChart.Infrastructure.Tenancy;
using ExChart.TestSupport;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ExChart.Persistence.Tests;

[Collection(PostgresCollectionDefinition.Name)]
public sealed class ImportPersistenceTests(PostgresDatabaseFixture fixture) : PersistenceTestBase(fixture)
{
    [Fact]
    public async Task ImportPersistsVersionColumnsMetricsAndDashboard()
    {
        var (userId, organizationId) = await CreateTenantAsync("import");

        var persisted = await ImportAsync(organizationId, userId);

        await using var db = ContextFor(organizationId);
        var version = await db.DatasetVersions
            .Include(v => v.Columns).ThenInclude(c => c.TopValues)
            .Include(v => v.QualityIssues)
            .Include(v => v.Metrics)
            .Include(v => v.Dimensions)
            .SingleAsync(v => v.Id == persisted.DatasetVersionId);

        Assert.Equal(1, persisted.VersionNumber);
        Assert.False(persisted.ReusedExisting);
        Assert.Equal(6, version.RowCount);
        Assert.Equal(7, version.ColumnCount);
        Assert.Equal(100, version.QualityScore);
        Assert.Equal(7, version.Columns.Count);
        Assert.Equal(6, version.Metrics.Count);
        Assert.Equal(3, version.Dimensions.Count);

        var salesColumn = Assert.Single(version.Columns, c => c.Name == "SalesAmount");
        Assert.Equal("Integer", salesColumn.DataType);
        Assert.Equal("Currency", salesColumn.SemanticType);
        Assert.Equal(7000m, salesColumn.SumValue);

        var profit = Assert.Single(version.Metrics, m => m.Name == "Profit");
        Assert.Equal("Subtract", profit.ExpressionOperator);
        Assert.NotNull(profit.ExpressionLeftMetricKey);
        Assert.NotNull(profit.ExpressionRightMetricKey);

        var margin = Assert.Single(version.Metrics, m => m.Name == "Profit Margin");
        Assert.Equal("Divide", margin.ExpressionOperator);

        var region = Assert.Single(version.Dimensions, d => d.Column == "Region");
        Assert.Equal("Geographic", region.Kind);

        var job = await db.ImportJobs.SingleAsync(j => j.ResultDatasetVersionId == persisted.DatasetVersionId);
        Assert.Equal(ImportStatus.Completed, job.Status);
        Assert.Equal(persisted.VersionNumber, job.ResultVersionNumber);
        Assert.NotNull(job.CompletedAt);

        var dataset = await db.Datasets.Include(d => d.Versions).SingleAsync(d => d.Id == persisted.DatasetId);
        Assert.Equal("sales", dataset.Name);
        Assert.Single(dataset.Versions);
    }

    [Fact]
    public async Task PersistedContentMatchesPipelineOutputWithoutChangingContracts()
    {
        var (userId, organizationId) = await CreateTenantAsync("contract");
        var analysis = new AnalysisPipeline().Analyze(
            new MemoryStream(Encoding.UTF8.GetBytes(SalesCsv)), "sales.csv");

        var persisted = await ImportAsync(organizationId, userId);

        await using var db = ContextFor(organizationId);
        var metrics = await db.Metrics
            .Where(m => m.DatasetVersionId == persisted.DatasetVersionId)
            .ToListAsync();
        var dimensions = await db.Dimensions
            .Where(d => d.DatasetVersionId == persisted.DatasetVersionId)
            .ToListAsync();
        var dashboard = await db.Dashboards
            .Include(d => d.Sections)
            .SingleAsync(d => d.Id == persisted.DashboardId);

        Assert.Equal(
            analysis.SemanticModel.Metrics.Select(m => m.Id).Order(),
            metrics.Select(m => m.MetricKey).Order());
        Assert.Equal(
            analysis.SemanticModel.Dimensions.Select(d => d.Id).Order(),
            dimensions.Select(d => d.DimensionKey).Order());
        Assert.Equal(analysis.Dashboard.Sections.Count, dashboard.Sections.Count);
        Assert.Equal(analysis.Dashboard.Title, dashboard.Title);
        Assert.Equal(DashboardStatus.Draft, dashboard.Status);
    }

    [Fact]
    public async Task DashboardWidgetsPreserveSectionOrderAndMetricReferences()
    {
        var (userId, organizationId) = await CreateTenantAsync("widgets");
        var persisted = await ImportAsync(organizationId, userId);

        await using var db = ContextFor(organizationId);
        var sections = await db.DashboardSections
            .Where(s => s.DashboardId == persisted.DashboardId)
            .Include(s => s.Widgets).ThenInclude(w => w.Metrics)
            .OrderBy(s => s.Ordinal)
            .ToListAsync();

        Assert.Equal(
            new[] { "Executive overview", "Trend over time", "Performance by region", "Composition", "Detail table" },
            sections.Select(s => s.Title));
        Assert.All(sections, section => Assert.NotEmpty(section.Widgets));
        Assert.All(sections.SelectMany(s => s.Widgets), widget => Assert.NotEmpty(widget.Metrics));
        Assert.All(
            sections.SelectMany(s => s.Widgets).SelectMany(w => w.Metrics),
            metric => Assert.StartsWith("metric:", metric.MetricKey));

        var trend = Assert.Single(sections, s => s.Title == "Trend over time");
        var trendWidget = Assert.Single(trend.Widgets);
        Assert.Equal("Line", trendWidget.Kind);
    }

    [Fact]
    public async Task IdempotencyKeyReusesCompletedImport()
    {
        var (userId, organizationId) = await CreateTenantAsync("idempotent");

        var first = await ImportAsync(organizationId, userId, idempotencyKey: "upload-1");
        var second = await ImportAsync(organizationId, userId, idempotencyKey: "upload-1");

        Assert.False(first.ReusedExisting);
        Assert.True(second.ReusedExisting);
        Assert.Equal(first.DatasetVersionId, second.DatasetVersionId);
        Assert.Equal(first.DashboardId, second.DashboardId);

        await using var db = ContextFor(organizationId);
        Assert.Single(await db.ImportJobs.ToListAsync());
        Assert.Single(await db.DatasetVersions.ToListAsync());
        Assert.Single(await db.Dashboards.ToListAsync());
    }

    [Fact]
    public async Task ImportingAgainIntoDatasetCreatesNextVersion()
    {
        var (userId, organizationId) = await CreateTenantAsync("versions");

        var first = await ImportAsync(organizationId, userId);
        var second = await ImportAsync(organizationId, userId, datasetId: first.DatasetId);

        Assert.Equal(1, first.VersionNumber);
        Assert.Equal(2, second.VersionNumber);
        Assert.NotEqual(first.DatasetVersionId, second.DatasetVersionId);

        await using var db = ContextFor(organizationId);
        var versions = await db.DatasetVersions
            .Where(v => v.DatasetId == first.DatasetId)
            .OrderBy(v => v.VersionNumber)
            .ToListAsync();

        Assert.Equal(new[] { 1, 2 }, versions.Select(v => v.VersionNumber));
        Assert.Single(await db.Datasets.ToListAsync());
        Assert.Equal(2, await db.Dashboards.CountAsync());
    }

    [Fact]
    public async Task FailedImportMarksJobFailedAndWritesNoVersion()
    {
        var (userId, organizationId) = await CreateTenantAsync("failed");
        await using var db = ContextFor(organizationId);
        var service = new WorkbookImportService(db, TenantContext.For(organizationId), new AnalysisPipeline());
        await using var stream = new MemoryStream("not a workbook"u8.ToArray());

        await Assert.ThrowsAsync<IngestionException>(() =>
            service.ImportAsync(stream, "report.xlsx", userId));

        await using var verify = ContextFor(organizationId);
        var job = await verify.ImportJobs.SingleAsync();
        Assert.Equal(ImportStatus.Failed, job.Status);
        Assert.NotNull(job.ErrorMessage);
        Assert.Contains("not a readable Excel workbook", job.ErrorMessage);
        Assert.Empty(await verify.Datasets.ToListAsync());
        Assert.Empty(await verify.DatasetVersions.ToListAsync());
        Assert.Empty(await verify.Dashboards.ToListAsync());
    }
}
