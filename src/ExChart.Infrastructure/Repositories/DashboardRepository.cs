using ExChart.Domain.Persistence;
using ExChart.Infrastructure.Persistence;
using ExChart.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace ExChart.Infrastructure.Repositories;

public interface IDashboardRepository
{
    Task<IReadOnlyList<Dashboard>> ListAsync(CancellationToken cancellationToken = default);

    Task<Dashboard?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    Task AddAsync(Dashboard dashboard, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed class DashboardRepository(ExChartDbContext db, ITenantContext tenant)
    : TenantScopedRepository(db, tenant), IDashboardRepository
{
    public async Task<IReadOnlyList<Dashboard>> ListAsync(CancellationToken cancellationToken = default)
    {
        EnsureTenantResolved();
        return await Db.Dashboards
            .AsNoTracking()
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<Dashboard?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        EnsureTenantResolved();
        return await Db.Dashboards
            .AsNoTracking()
            .Include(d => d.Sections.OrderBy(s => s.Ordinal))
            .ThenInclude(s => s.Widgets.OrderBy(w => w.Ordinal))
            .ThenInclude(w => w.Metrics.OrderBy(m => m.Ordinal))
            .Include(d => d.Sections)
            .ThenInclude(s => s.Widgets)
            .ThenInclude(w => w.Values.OrderBy(v => v.Ordinal))
            .Include(d => d.Filters.OrderBy(f => f.Ordinal))
            .Include(d => d.Insights.OrderBy(i => i.Ordinal))
            .FirstOrDefaultAsync(d => d.Id == id, cancellationToken);
    }

    public async Task AddAsync(Dashboard dashboard, CancellationToken cancellationToken = default)
    {
        EnsureOwnedByCurrentTenant(dashboard);
        Db.Dashboards.Add(dashboard);
        await Db.SaveChangesAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        Db.SaveChangesAsync(cancellationToken);
}
