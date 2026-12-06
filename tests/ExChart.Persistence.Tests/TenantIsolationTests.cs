using ExChart.Domain.Persistence;
using ExChart.Infrastructure.Importing;
using ExChart.Infrastructure.Repositories;
using ExChart.Infrastructure.Tenancy;
using ExChart.TestSupport;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ExChart.Persistence.Tests;

/// <summary>
/// Cross-tenant access is a release gate: every read, write and import path is exercised with two
/// organisations that own identically shaped data.
/// </summary>
[Collection(PostgresCollectionDefinition.Name)]
public sealed class TenantIsolationTests(PostgresDatabaseFixture fixture) : PersistenceTestBase(fixture)
{
    [Fact]
    public async Task DatasetReadsAreScopedToTheActiveOrganisation()
    {
        var (userA, orgA) = await CreateTenantAsync("tenant-a");
        var (userB, orgB) = await CreateTenantAsync("tenant-b");

        var datasetA = await ImportAsync(orgA, userA);
        var datasetB = await ImportAsync(orgB, userB);

        await using var dbA = ContextFor(orgA);
        var repository = new DatasetRepository(dbA, TenantContext.For(orgA));

        var listed = await repository.ListAsync();
        Assert.Single(listed);
        Assert.Equal(datasetA.DatasetId, listed[0].Id);

        Assert.Null(await repository.FindAsync(datasetB.DatasetId));
        Assert.NotNull(await repository.FindAsync(datasetA.DatasetId));
        Assert.Null(await repository.FindWithVersionsAsync(datasetB.DatasetId));
    }

    [Fact]
    public async Task DashboardAndImportJobReadsAreScopedToTheActiveOrganisation()
    {
        var (userA, orgA) = await CreateTenantAsync("dash-a");
        var (userB, orgB) = await CreateTenantAsync("dash-b");

        var a = await ImportAsync(orgA, userA);
        var b = await ImportAsync(orgB, userB);

        await using var dbA = ContextFor(orgA);
        var dashboards = new DashboardRepository(dbA, TenantContext.For(orgA));
        var jobs = new ImportJobRepository(dbA, TenantContext.For(orgA));

        Assert.Single(await dashboards.ListAsync());
        Assert.Null(await dashboards.FindAsync(b.DashboardId));
        var dashboard = await dashboards.FindAsync(a.DashboardId);
        Assert.NotNull(dashboard);
        Assert.NotEmpty(dashboard!.Sections);

        Assert.Single(await jobs.ListRecentAsync(10));
        Assert.Null(await jobs.FindAsync(Guid.NewGuid()));
        Assert.Null(await jobs.FindByIdempotencyKeyAsync("not-used"));
    }

    [Fact]
    public async Task WritingAnotherOrganisationsRowIsRejected()
    {
        var (_, orgA) = await CreateTenantAsync("write-a");
        var (_, orgB) = await CreateTenantAsync("write-b");
        var now = DateTimeOffset.UtcNow;

        await using var dbA = ContextFor(orgA);
        var repository = new DatasetRepository(dbA, TenantContext.For(orgA));

        var foreign = new Dataset
        {
            Id = Guid.CreateVersion7(),
            OrganizationId = orgB,
            Name = "foreign",
            SourceFileName = "foreign.csv",
            CreatedByUserId = Guid.CreateVersion7(),
            CreatedAt = now,
            UpdatedAt = now,
        };

        await Assert.ThrowsAsync<CrossTenantAccessException>(() => repository.AddAsync(foreign));

        await using var verifyB = ContextFor(orgB);
        Assert.Empty(await verifyB.Datasets.ToListAsync());
    }

    [Fact]
    public async Task ImportingIntoAnotherOrganisationsDatasetIsRejected()
    {
        var (userA, orgA) = await CreateTenantAsync("foreign-a");
        var (userB, orgB) = await CreateTenantAsync("foreign-b");
        var b = await ImportAsync(orgB, userB);

        await using var dbA = ContextFor(orgA);
        var service = new WorkbookImportService(dbA, TenantContext.For(orgA), new Analytics.AnalysisPipeline());
        await using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(SalesCsv));

        await Assert.ThrowsAsync<DatasetNotFoundException>(() =>
            service.ImportAsync(stream, "sales.csv", userA, datasetId: b.DatasetId));

        await using var verifyB = ContextFor(orgB);
        var versions = await verifyB.DatasetVersions
            .Where(v => v.DatasetId == b.DatasetId)
            .ToListAsync();
        Assert.Single(versions);
    }

    [Fact]
    public async Task UnresolvedTenantSeesNothingAndCannotImport()
    {
        var (userId, organizationId) = await CreateTenantAsync("resolved");
        await ImportAsync(organizationId, userId);

        await using var anonymous = ContextFor(Guid.Empty);
        Assert.Empty(await anonymous.Datasets.ToListAsync());
        Assert.Empty(await anonymous.Dashboards.ToListAsync());
        Assert.Empty(await anonymous.ImportJobs.ToListAsync());

        var repository = new DatasetRepository(anonymous, new TenantContext());
        await Assert.ThrowsAsync<TenantNotResolvedException>(() => repository.ListAsync());
        await Assert.ThrowsAsync<TenantNotResolvedException>(() => repository.FindAsync(Guid.NewGuid()));

        var service = new WorkbookImportService(anonymous, new TenantContext(), new Analytics.AnalysisPipeline());
        await using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(SalesCsv));
        await Assert.ThrowsAsync<TenantNotResolvedException>(() =>
            service.ImportAsync(stream, "sales.csv", userId));
    }

    [Fact]
    public async Task TenantFilterIsPerContextNotPinnedByModelCaching()
    {
        var (userA, orgA) = await CreateTenantAsync("cache-a");
        var (userB, orgB) = await CreateTenantAsync("cache-b");
        await ImportAsync(orgA, userA);
        await ImportAsync(orgB, userB);

        await using var dbA = ContextFor(orgA);
        await using var dbB = ContextFor(orgB);

        var namesA = await dbA.Datasets.Select(d => d.OrganizationId).ToListAsync();
        var namesB = await dbB.Datasets.Select(d => d.OrganizationId).ToListAsync();

        Assert.All(namesA, id => Assert.Equal(orgA, id));
        Assert.All(namesB, id => Assert.Equal(orgB, id));
        Assert.NotEqual(orgA, orgB);
    }
}
