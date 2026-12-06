using ExChart.Domain.Persistence;

namespace ExChart.Infrastructure.Identity;

/// <summary>
/// Named authorisation policies shared by the API host and its tests. A role may read all tenant
/// data; only the data roles may import; organisation administration is Owner/Administrator.
/// </summary>
public static class AuthPolicies
{
    public const string DataRead = "data:read";

    public const string DataWrite = "data:write";

    public const string OrganizationManage = "organization:manage";

    public const string DashboardManage = "dashboard:manage";

    public static readonly string[] Readers =
    [
        nameof(OrganizationRole.Owner),
        nameof(OrganizationRole.Administrator),
        nameof(OrganizationRole.DataAdministrator),
        nameof(OrganizationRole.Analyst),
        nameof(OrganizationRole.DashboardEditor),
        nameof(OrganizationRole.Viewer),
    ];

    public static readonly string[] Writers =
    [
        nameof(OrganizationRole.Owner),
        nameof(OrganizationRole.Administrator),
        nameof(OrganizationRole.DataAdministrator),
        nameof(OrganizationRole.Analyst),
    ];

    /// <summary>Roles that may edit, publish and restore dashboards.</summary>
    public static readonly string[] DashboardEditors =
    [
        nameof(OrganizationRole.Owner),
        nameof(OrganizationRole.Administrator),
        nameof(OrganizationRole.DataAdministrator),
        nameof(OrganizationRole.Analyst),
        nameof(OrganizationRole.DashboardEditor),
    ];

    public static readonly string[] Administrators =
    [
        nameof(OrganizationRole.Owner),
        nameof(OrganizationRole.Administrator),
    ];
}
