using ExChart.Analytics;
using ExChart.Domain.Persistence;
using ExChart.Infrastructure.Persistence;
using ExChart.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace ExChart.Infrastructure.Importing;

public sealed record PersistedImport(
    Guid ImportJobId,
    Guid DatasetId,
    Guid DatasetVersionId,
    Guid DashboardId,
    int VersionNumber,
    bool ReusedExisting);

public sealed class DatasetNotFoundException(Guid id)
    : InvalidOperationException($"Dataset '{id}' was not found in the active organisation.");

/// <summary>
/// Persists the result of the unchanged analysis pipeline. The workbook is analysed, then a
/// dataset version and a generated dashboard draft are written in one transaction so an interrupted
/// import never leaves a partially populated version behind.
/// </summary>
public sealed class WorkbookImportService(
    ExChartDbContext db,
    ITenantContext tenant,
    AnalysisPipeline pipeline)
{
    public async Task<PersistedImport> ImportAsync(
        Stream content,
        string fileName,
        Guid userId,
        string? sheetName = null,
        string? idempotencyKey = null,
        Guid? datasetId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        if (!tenant.IsResolved)
        {
            throw new TenantNotResolvedException();
        }

        if (userId == Guid.Empty)
        {
            throw new ArgumentException("A user id is required to record who imported the workbook.", nameof(userId));
        }

        var organizationId = tenant.OrganizationId;
        var normalizedKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();

        if (normalizedKey is not null)
        {
            var completed = await FindCompletedImportAsync(normalizedKey, cancellationToken);
            if (completed is not null)
            {
                return completed;
            }
        }

        var now = DateTimeOffset.UtcNow;
        var job = new ImportJob
        {
            Id = Guid.CreateVersion7(),
            OrganizationId = organizationId,
            DatasetId = datasetId,
            FileName = Path.GetFileName(fileName),
            SheetName = sheetName,
            IdempotencyKey = normalizedKey,
            Status = ImportStatus.Pending,
            CreatedAt = now,
        };

        db.ImportJobs.Add(job);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (normalizedKey is not null)
        {
            // A concurrent request with the same idempotency key won the insert race.
            db.ChangeTracker.Clear();
            var completed = await FindCompletedImportAsync(normalizedKey, cancellationToken);
            if (completed is not null)
            {
                return completed;
            }

            throw;
        }

        try
        {
            var analysis = pipeline.Analyze(content, fileName, sheetName, cancellationToken);

            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

            job.Status = ImportStatus.Running;
            job.StartedAt = now;

            var dataset = await ResolveDatasetAsync(datasetId, fileName, organizationId, userId, now, cancellationToken);
            var versionNumber = dataset.Versions.Count == 0
                ? 1
                : dataset.Versions.Max(v => v.VersionNumber) + 1;

            var version = AnalysisPersistenceMapper.MapVersion(analysis, organizationId, dataset.Id, versionNumber, now);
            dataset.Versions.Add(version);

            var dashboard = AnalysisPersistenceMapper.MapDashboard(
                analysis.Dashboard, analysis.WidgetSeries, organizationId, version.Id, userId, now);
            db.Dashboards.Add(dashboard);

            dataset.UpdatedAt = now;
            job.DatasetId = dataset.Id;
            job.ResultDatasetVersionId = version.Id;
            job.ResultDashboardId = dashboard.Id;
            job.ResultVersionNumber = versionNumber;
            job.Status = ImportStatus.Completed;
            job.CompletedAt = DateTimeOffset.UtcNow;

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return new PersistedImport(job.Id, dataset.Id, version.Id, dashboard.Id, versionNumber, ReusedExisting: false);
        }
        catch (Exception exception)
        {
            await MarkFailedAsync(job, exception);
            throw;
        }
    }

    private async Task<Dataset> ResolveDatasetAsync(
        Guid? datasetId,
        string fileName,
        Guid organizationId,
        Guid userId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (datasetId is null)
        {
            var created = new Dataset
            {
                Id = Guid.CreateVersion7(),
                OrganizationId = organizationId,
                Name = Path.GetFileNameWithoutExtension(fileName),
                SourceFileName = Path.GetFileName(fileName),
                CreatedByUserId = userId,
                CreatedAt = now,
                UpdatedAt = now,
            };
            db.Datasets.Add(created);
            return created;
        }

        return await db.Datasets
                   .Include(d => d.Versions)
                   .FirstOrDefaultAsync(d => d.Id == datasetId, cancellationToken)
               ?? throw new DatasetNotFoundException(datasetId.Value);
    }

    private async Task<PersistedImport?> FindCompletedImportAsync(string idempotencyKey, CancellationToken cancellationToken)
    {
        var existing = await db.ImportJobs
            .AsNoTracking()
            .FirstOrDefaultAsync(j => j.IdempotencyKey == idempotencyKey, cancellationToken);

        if (existing is
            {
                Status: ImportStatus.Completed,
                DatasetId: not null,
                ResultDatasetVersionId: not null,
                ResultDashboardId: not null,
                ResultVersionNumber: not null,
            })
        {
            return new PersistedImport(
                existing.Id,
                existing.DatasetId.Value,
                existing.ResultDatasetVersionId.Value,
                existing.ResultDashboardId.Value,
                existing.ResultVersionNumber.Value,
                ReusedExisting: true);
        }

        return null;
    }

    private async Task MarkFailedAsync(ImportJob job, Exception exception)
    {
        // The transaction is rolled back on dispose; detach its entities before recording the failure.
        db.ChangeTracker.Clear();

        job.Status = ImportStatus.Failed;
        job.CompletedAt = DateTimeOffset.UtcNow;
        job.ErrorMessage = exception.Message.Length > 2000 ? exception.Message[..2000] : exception.Message;

        db.ImportJobs.Update(job);
        await db.SaveChangesAsync(CancellationToken.None);
    }
}
