namespace ExChart.Domain.Persistence;

public enum ImportStatus
{
    Pending = 0,
    Running = 1,
    Completed = 2,
    Failed = 3,
}

/// <summary>
/// Durable record of one import attempt. Idempotency keys are unique per organisation so a
/// retried upload cannot create a second dataset version.
/// </summary>
public sealed class ImportJob : ITenantEntity
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid? DatasetId { get; set; }

    public Guid? ResultDatasetVersionId { get; set; }

    public Guid? ResultDashboardId { get; set; }

    public int? ResultVersionNumber { get; set; }

    public string FileName { get; set; } = string.Empty;

    public string? SheetName { get; set; }

    public string? IdempotencyKey { get; set; }

    public ImportStatus Status { get; set; }

    public string? ErrorMessage { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? StartedAt { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }
}
