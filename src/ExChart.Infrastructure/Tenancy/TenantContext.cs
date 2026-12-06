namespace ExChart.Infrastructure.Tenancy;

/// <summary>
/// The resolved organisation for the current request. It is set by the authentication layer from
/// the validated principal, never from a request body, query string or header supplied directly
/// by the client.
/// </summary>
public interface ITenantContext
{
    Guid OrganizationId { get; }

    bool IsResolved { get; }
}

public sealed class TenantContext : ITenantContext
{
    public Guid OrganizationId { get; set; }

    public bool IsResolved => OrganizationId != Guid.Empty;

    public static TenantContext For(Guid organizationId) => new() { OrganizationId = organizationId };
}

public sealed class TenantNotResolvedException()
    : InvalidOperationException("No organisation context has been resolved for this request.");
