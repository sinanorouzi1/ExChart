using ExChart.Domain.Persistence;
using ExChart.Infrastructure.Persistence;
using ExChart.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace ExChart.Infrastructure.Repositories;

public interface IDatasetRepository
{
    Task<IReadOnlyList<Dataset>> ListAsync(CancellationToken cancellationToken = default);

    Task<Dataset?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Dataset?> FindWithVersionsAsync(Guid id, CancellationToken cancellationToken = default);

    Task AddAsync(Dataset dataset, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed class DatasetRepository(ExChartDbContext db, ITenantContext tenant)
    : TenantScopedRepository(db, tenant), IDatasetRepository
{
    public async Task<IReadOnlyList<Dataset>> ListAsync(CancellationToken cancellationToken = default)
    {
        EnsureTenantResolved();
        return await Db.Datasets
            .AsNoTracking()
            .OrderByDescending(d => d.UpdatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<Dataset?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        EnsureTenantResolved();
        return await Db.Datasets
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == id, cancellationToken);
    }

    public async Task<Dataset?> FindWithVersionsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        EnsureTenantResolved();
        return await Db.Datasets
            .Include(d => d.Versions)
            .FirstOrDefaultAsync(d => d.Id == id, cancellationToken);
    }

    public async Task AddAsync(Dataset dataset, CancellationToken cancellationToken = default)
    {
        EnsureOwnedByCurrentTenant(dataset);
        Db.Datasets.Add(dataset);
        await Db.SaveChangesAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        Db.SaveChangesAsync(cancellationToken);
}
