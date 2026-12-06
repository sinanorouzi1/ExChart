using System.Text.Json;
using ExChart.Domain.Persistence;
using ExChart.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ExChart.Infrastructure.Dashboards;

public sealed class DashboardOperationException(string code, string message, int statusCode)
    : Exception(message)
{
    public string Code { get; } = code;

    public int StatusCode { get; } = statusCode;
}

public sealed record DashboardUpdateRequest(
    string? Title,
    string? Subtitle,
    IReadOnlyList<DashboardSectionUpdate>? Sections);

public sealed record DashboardSectionUpdate(
    Guid SectionId,
    string? Title,
    string? Description,
    IReadOnlyList<DashboardWidgetUpdate>? Widgets);

public sealed record DashboardWidgetUpdate(Guid WidgetId, string? Title);

public sealed record DashboardRevisionSummary(
    int VersionNumber,
    bool IsPublished,
    Guid CreatedByUserId,
    DateTimeOffset CreatedAt);

/// <summary>
/// Presentation state of a dashboard at one version. The structure (sections, widgets, metric and
/// dimension references) is snapshotted too, so an audit can reconstruct exactly what was published.
/// </summary>
internal sealed record DashboardSnapshot(
    string Title,
    string Subtitle,
    string? PrimaryTemporalDimensionKey,
    IReadOnlyList<DashboardSectionSnapshot> Sections);

internal sealed record DashboardSectionSnapshot(
    Guid Id,
    string Title,
    string? Description,
    IReadOnlyList<DashboardWidgetSnapshot> Widgets);

internal sealed record DashboardWidgetSnapshot(
    Guid Id,
    string Title,
    string Kind,
    string? DimensionKey,
    IReadOnlyList<string> MetricKeys);

/// <summary>
/// Editing, publishing and version history for dashboards. Only presentation fields can change:
/// metric and dimension references are fixed to the immutable dataset version, so an edit can never
/// point a widget at numbers that were not computed for it.
/// </summary>
public sealed class DashboardStudioService(ExChartDbContext db, TimeProvider time)
{
    private static readonly JsonSerializerOptions SnapshotJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public async Task<Dashboard> UpdateAsync(
        Guid dashboardId,
        Guid userId,
        DashboardUpdateRequest update,
        CancellationToken cancellationToken = default)
    {
        var dashboard = await LoadTrackedAsync(dashboardId, cancellationToken);

        if (update.Title is not null)
        {
            var title = update.Title.Trim();
            if (title.Length is 0 or > 200)
            {
                throw Invalid("The dashboard title must be 1-200 characters.");
            }

            dashboard.Title = title;
        }

        if (update.Subtitle is not null)
        {
            var subtitle = update.Subtitle.Trim();
            if (subtitle.Length > 1000)
            {
                throw Invalid("The dashboard subtitle must be at most 1000 characters.");
            }

            dashboard.Subtitle = subtitle;
        }

        if (update.Sections is { Count: > 0 } sections)
        {
            foreach (var sectionUpdate in sections)
            {
                var section = dashboard.Sections.FirstOrDefault(s => s.Id == sectionUpdate.SectionId)
                    ?? throw new DashboardOperationException(
                        "section_not_found",
                        $"Section '{sectionUpdate.SectionId}' does not belong to this dashboard.",
                        404);

                if (sectionUpdate.Title is not null)
                {
                    var title = sectionUpdate.Title.Trim();
                    if (title.Length is 0 or > 200)
                    {
                        throw Invalid("A section title must be 1-200 characters.");
                    }

                    section.Title = title;
                }

                if (sectionUpdate.Description is not null)
                {
                    var description = sectionUpdate.Description.Trim();
                    if (description.Length > 1000)
                    {
                        throw Invalid("A section description must be at most 1000 characters.");
                    }

                    section.Description = description.Length == 0 ? null : description;
                }

                foreach (var widgetUpdate in sectionUpdate.Widgets ?? [])
                {
                    var widget = section.Widgets.FirstOrDefault(w => w.Id == widgetUpdate.WidgetId)
                        ?? throw new DashboardOperationException(
                            "widget_not_found",
                            $"Widget '{widgetUpdate.WidgetId}' does not belong to section '{section.Id}'.",
                            404);

                    if (widgetUpdate.Title is not null)
                    {
                        var title = widgetUpdate.Title.Trim();
                        if (title.Length is 0 or > 200)
                        {
                            throw Invalid("A widget title must be 1-200 characters.");
                        }

                        widget.Title = title;
                    }
                }
            }
        }

        var now = time.GetUtcNow();
        dashboard.VersionNumber++;
        dashboard.UpdatedAt = now;
        dashboard.UpdatedByUserId = userId;

        AddRevision(dashboard, userId, now, dashboard.Status == DashboardStatus.Published);

        await db.SaveChangesAsync(cancellationToken);
        return dashboard;
    }

    public async Task<Dashboard> PublishAsync(
        Guid dashboardId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var dashboard = await LoadTrackedAsync(dashboardId, cancellationToken);
        if (dashboard.Status == DashboardStatus.Published)
        {
            throw new DashboardOperationException(
                "already_published",
                "This dashboard is already published.",
                409);
        }

        var now = time.GetUtcNow();
        dashboard.Status = DashboardStatus.Published;
        dashboard.PublishedAt = now;
        dashboard.PublishedByUserId = userId;
        dashboard.VersionNumber++;
        dashboard.UpdatedAt = now;
        dashboard.UpdatedByUserId = userId;

        AddRevision(dashboard, userId, now, isPublished: true);

        await db.SaveChangesAsync(cancellationToken);
        return dashboard;
    }

    public async Task<Dashboard> UnpublishAsync(
        Guid dashboardId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var dashboard = await LoadTrackedAsync(dashboardId, cancellationToken);
        if (dashboard.Status != DashboardStatus.Published)
        {
            throw new DashboardOperationException(
                "not_published",
                "This dashboard is not published.",
                409);
        }

        var now = time.GetUtcNow();
        dashboard.Status = DashboardStatus.Draft;
        dashboard.VersionNumber++;
        dashboard.UpdatedAt = now;
        dashboard.UpdatedByUserId = userId;

        AddRevision(dashboard, userId, now, isPublished: false);

        await db.SaveChangesAsync(cancellationToken);
        return dashboard;
    }

    public async Task<IReadOnlyList<DashboardRevisionSummary>> ListRevisionsAsync(
        Guid dashboardId,
        CancellationToken cancellationToken = default)
    {
        await EnsureExistsAsync(dashboardId, cancellationToken);

        return await db.DashboardRevisions
            .AsNoTracking()
            .Where(r => r.DashboardId == dashboardId)
            .OrderByDescending(r => r.VersionNumber)
            .Select(r => new DashboardRevisionSummary(
                r.VersionNumber, r.IsPublished, r.CreatedByUserId, r.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<string> GetRevisionSnapshotAsync(
        Guid dashboardId,
        int versionNumber,
        CancellationToken cancellationToken = default)
    {
        var revision = await db.DashboardRevisions
            .AsNoTracking()
            .FirstOrDefaultAsync(
                r => r.DashboardId == dashboardId && r.VersionNumber == versionNumber,
                cancellationToken)
            ?? throw new DashboardOperationException(
                "revision_not_found",
                $"Version {versionNumber} was not found for this dashboard.",
                404);

        return revision.Snapshot;
    }

    public async Task<Dashboard> RestoreAsync(
        Guid dashboardId,
        int versionNumber,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var dashboard = await LoadTrackedAsync(dashboardId, cancellationToken);
        var snapshotJson = await GetRevisionSnapshotAsync(dashboardId, versionNumber, cancellationToken);
        var snapshot = JsonSerializer.Deserialize<DashboardSnapshot>(snapshotJson, SnapshotJson)
            ?? throw new DashboardOperationException(
                "revision_invalid",
                $"Version {versionNumber} could not be read.",
                422);

        dashboard.Title = snapshot.Title;
        dashboard.Subtitle = snapshot.Subtitle;
        dashboard.PrimaryTemporalDimensionKey = snapshot.PrimaryTemporalDimensionKey;

        foreach (var sectionSnapshot in snapshot.Sections)
        {
            var section = dashboard.Sections.FirstOrDefault(s => s.Id == sectionSnapshot.Id);
            if (section is null)
            {
                continue;
            }

            section.Title = sectionSnapshot.Title;
            section.Description = sectionSnapshot.Description;

            foreach (var widgetSnapshot in sectionSnapshot.Widgets)
            {
                var widget = section.Widgets.FirstOrDefault(w => w.Id == widgetSnapshot.Id);
                if (widget is not null)
                {
                    widget.Title = widgetSnapshot.Title;
                }
            }
        }

        var now = time.GetUtcNow();
        dashboard.VersionNumber++;
        dashboard.UpdatedAt = now;
        dashboard.UpdatedByUserId = userId;

        AddRevision(dashboard, userId, now, dashboard.Status == DashboardStatus.Published);

        await db.SaveChangesAsync(cancellationToken);
        return dashboard;
    }

    private async Task<Dashboard> LoadTrackedAsync(Guid dashboardId, CancellationToken cancellationToken) =>
        await db.Dashboards
            .Include(d => d.Sections)
            .ThenInclude(s => s.Widgets)
            .ThenInclude(w => w.Metrics)
            .FirstOrDefaultAsync(d => d.Id == dashboardId, cancellationToken)
        ?? throw new DashboardOperationException(
            "dashboard_not_found",
            $"Dashboard '{dashboardId}' was not found in this organisation.",
            404);

    private async Task EnsureExistsAsync(Guid dashboardId, CancellationToken cancellationToken)
    {
        if (!await db.Dashboards.AnyAsync(d => d.Id == dashboardId, cancellationToken))
        {
            throw new DashboardOperationException(
                "dashboard_not_found",
                $"Dashboard '{dashboardId}' was not found in this organisation.",
                404);
        }
    }

    private void AddRevision(Dashboard dashboard, Guid userId, DateTimeOffset now, bool isPublished)
    {
        var snapshot = new DashboardSnapshot(
            dashboard.Title,
            dashboard.Subtitle,
            dashboard.PrimaryTemporalDimensionKey,
            dashboard.Sections
                .OrderBy(s => s.Ordinal)
                .Select(s => new DashboardSectionSnapshot(
                    s.Id,
                    s.Title,
                    s.Description,
                    s.Widgets
                        .OrderBy(w => w.Ordinal)
                        .Select(w => new DashboardWidgetSnapshot(
                            w.Id,
                            w.Title,
                            w.Kind,
                            w.DimensionKey,
                            w.Metrics.OrderBy(m => m.Ordinal).Select(m => m.MetricKey).ToList()))
                        .ToList()))
                .ToList());

        db.DashboardRevisions.Add(new DashboardRevision
        {
            Id = Guid.CreateVersion7(),
            OrganizationId = dashboard.OrganizationId,
            DashboardId = dashboard.Id,
            VersionNumber = dashboard.VersionNumber,
            Snapshot = JsonSerializer.Serialize(snapshot, SnapshotJson),
            IsPublished = isPublished,
            CreatedByUserId = userId,
            CreatedAt = now,
        });
    }

    private static DashboardOperationException Invalid(string message) =>
        new("dashboard_invalid", message, 400);
}
