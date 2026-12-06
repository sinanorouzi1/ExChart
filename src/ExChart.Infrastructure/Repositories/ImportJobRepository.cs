using ExChart.Domain.Persistence;
using ExChart.Infrastructure.Persistence;
using ExChart.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace ExChart.Infrastructure.Repositories;

public interface IImportJobRepository
{
    Task<IReadOnlyList<ImportJob>> ListRecentAsync(int take, CancellationToken cancellationToken = default);

    Task<ImportJob?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    Task<ImportJob?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default);

    Task AddAsync(ImportJob job, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed class ImportJobRepository(ExChartDbContext db, ITenantContext tenant)
    : TenantScopedRepository(db, tenant), IImportJobRepository
{
    public async Task<IReadOnlyList<ImportJob>> ListRecentAsync(int take, CancellationToken cancellationToken = default)
    {
        EnsureTenantResolved();
        return await Db.ImportJobs
            .AsNoTracking()
            .OrderByDescending(j => j.CreatedAt)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public async Task<ImportJob?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        EnsureTenantResolved();
        return await Db.ImportJobs
            .AsNoTracking()
            .FirstOrDefaultAsync(j => j.Id == id, cancellationToken);
    }

    public async Task<ImportJob?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default)
    {
        EnsureTenantResolved();
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        return await Db.ImportJobs
            .AsNoTracking()
            .FirstOrDefaultAsync(j => j.IdempotencyKey == idempotencyKey, cancellationToken);
    }

    public async Task AddAsync(ImportJob job, CancellationToken cancellationToken = default)
    {
        EnsureOwnedByCurrentTenant(job);
        Db.ImportJobs.Add(job);
        await Db.SaveChangesAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        Db.SaveChangesAsync(cancellationToken);
}
