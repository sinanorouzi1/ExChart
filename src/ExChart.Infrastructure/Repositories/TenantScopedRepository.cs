using ExChart.Domain.Persistence;
using ExChart.Infrastructure.Persistence;
using ExChart.Infrastructure.Tenancy;

namespace ExChart.Infrastructure.Repositories;

public sealed class CrossTenantAccessException(string message) : InvalidOperationException(message);

/// <summary>
/// Base for repositories over tenant-owned data. Reads rely on the DbContext query filter; writes
/// additionally assert the row's organisation so a caller cannot persist another tenant's record.
/// </summary>
public abstract class TenantScopedRepository(ExChartDbContext db, ITenantContext tenant)
{
    protected ExChartDbContext Db { get; } = db;

    protected Guid TenantId { get; } = tenant.OrganizationId;

    protected void EnsureTenantResolved()
    {
        if (TenantId == Guid.Empty)
        {
            throw new TenantNotResolvedException();
        }
    }

    protected void EnsureOwnedByCurrentTenant(ITenantEntity entity)
    {
        EnsureTenantResolved();
        if (entity.OrganizationId != TenantId)
        {
            throw new CrossTenantAccessException(
                $"Refusing to write {entity.GetType().Name} for organisation '{entity.OrganizationId}' while the active organisation is '{TenantId}'.");
        }
    }
}
