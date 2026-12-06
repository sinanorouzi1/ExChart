using System.Text;
using ExChart.Analytics;
using ExChart.Domain.Persistence;
using ExChart.Infrastructure.Importing;
using ExChart.Infrastructure.Persistence;
using ExChart.Infrastructure.Tenancy;
using ExChart.TestSupport;
using Xunit;

namespace ExChart.Persistence.Tests;

[Collection(PostgresCollectionDefinition.Name)]
public abstract class PersistenceTestBase(PostgresDatabaseFixture fixture)
{
    protected const string SalesCsv = """
        Date,Region,Product,Units,SalesAmount,CostAmount,CustomerID
        2024-01-05,North,Alpha,2,"$1,200.00","$700.00",C-001
        2024-01-18,South,Alpha,1,$600.00,$400.00,C-002
        2024-02-02,North,Beta,3,"$1,500.00","$900.00",C-001
        2024-02-20,South,Beta,2,"$800.00","$500.00",C-003
        2024-03-11,North,Alpha,1,"$900.00","$450.00",C-002
        2024-03-25,East,Gamma,4,"$2,000.00","$1,100.00",C-004
        """;

    protected PostgresDatabaseFixture Fixture { get; } = fixture;

    protected ExChartDbContext ContextFor(Guid organizationId) => Fixture.CreateContext(organizationId);

    protected static string NewSlug(string prefix) => $"{prefix}-{Guid.NewGuid():N}"[..24];

    protected async Task<(Guid UserId, Guid OrganizationId)> CreateTenantAsync(string prefix)
    {
        var now = DateTimeOffset.UtcNow;
        var slug = NewSlug(prefix);
        var user = User.Create($"{slug}@example.test", slug, "not-a-real-hash", now);
        var organization = Organization.Create(slug, slug, now);

        await using var db = ContextFor(organization.Id);
        db.Users.Add(user);
        db.Organizations.Add(organization);
        db.OrganizationMembers.Add(new OrganizationMember
        {
            OrganizationId = organization.Id,
            UserId = user.Id,
            Role = OrganizationRole.Owner,
            JoinedAt = now,
        });
        await db.SaveChangesAsync();

        return (user.Id, organization.Id);
    }

    protected async Task<PersistedImport> ImportAsync(
        Guid organizationId,
        Guid userId,
        string fileName = "sales.csv",
        string? idempotencyKey = null,
        Guid? datasetId = null,
        string csv = SalesCsv)
    {
        await using var db = ContextFor(organizationId);
        var service = new WorkbookImportService(db, TenantContext.For(organizationId), new AnalysisPipeline());
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        return await service.ImportAsync(
            stream,
            fileName,
            userId,
            idempotencyKey: idempotencyKey,
            datasetId: datasetId);
    }
}
