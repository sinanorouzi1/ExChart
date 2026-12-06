namespace ExChart.Domain.Persistence;

/// <summary>
/// Marks a row owned by exactly one organisation. Every tenant-owned table carries the
/// organisation id so query filters, indexes and (later) Row-Level Security can rely on it
/// without joining through parent tables.
/// </summary>
public interface ITenantEntity
{
    Guid OrganizationId { get; set; }
}
