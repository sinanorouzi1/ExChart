using ExChart.Domain.Persistence;
using ExChart.Infrastructure.Identity;

namespace ExChart.Api.Contracts;

public sealed record RegisterRequest(
    string Email,
    string DisplayName,
    string Password,
    string OrganizationName,
    string? OrganizationSlug);

public sealed record LoginRequest(string Email, string Password, Guid? OrganizationId);

public sealed record RefreshRequest(string RefreshToken);

public sealed record SwitchOrganizationRequest(Guid OrganizationId);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record VerifyEmailRequest(string Token);

public sealed record RequestPasswordResetRequest(string Email);

public sealed record ResetPasswordRequest(string Token, string NewPassword);

public sealed record CreateOrganizationRequest(string Name, string? Slug);

public sealed record UserResponse(Guid Id, string Email, string DisplayName);

public sealed record OrganizationResponse(Guid Id, string Name, string Slug, string Role);

public sealed record SessionResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshExpiresAt,
    UserResponse User,
    OrganizationResponse Organization,
    string Role)
{
    public static SessionResponse From(AuthSession session) => new(
        session.Access.Token,
        session.Access.ExpiresAt,
        session.RefreshToken,
        session.RefreshExpiresAt,
        new UserResponse(session.User.Id, session.User.Email, session.User.DisplayName),
        new OrganizationResponse(
            session.Organization.Id,
            session.Organization.Name,
            session.Organization.Slug,
            session.Role.ToString()),
        session.Role.ToString());
}

public sealed record OrganizationMembershipResponse(
    Guid Id,
    string Name,
    string Slug,
    string Role,
    DateTimeOffset JoinedAt)
{
    public static OrganizationMembershipResponse From(MembershipInfo membership) => new(
        membership.OrganizationId,
        membership.Name,
        membership.Slug,
        membership.Role.ToString(),
        membership.JoinedAt);
}

public sealed record ImportResponse(
    Guid ImportJobId,
    Guid DatasetId,
    Guid DatasetVersionId,
    Guid DashboardId,
    int VersionNumber,
    bool ReusedExisting);

public sealed record ImportJobResponse(
    Guid Id,
    Guid? DatasetId,
    Guid? DatasetVersionId,
    Guid? DashboardId,
    int? VersionNumber,
    string FileName,
    string? SheetName,
    string Status,
    string? ErrorMessage,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt)
{
    public static ImportJobResponse From(ImportJob job) => new(
        job.Id,
        job.DatasetId,
        job.ResultDatasetVersionId,
        job.ResultDashboardId,
        job.ResultVersionNumber,
        job.FileName,
        job.SheetName,
        job.Status.ToString(),
        job.ErrorMessage,
        job.CreatedAt,
        job.StartedAt,
        job.CompletedAt);
}

public sealed record DatasetResponse(
    Guid Id,
    string Name,
    string SourceFileName,
    Guid CreatedByUserId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<DatasetVersionSummaryResponse> Versions)
{
    public static DatasetResponse From(Dataset dataset) => new(
        dataset.Id,
        dataset.Name,
        dataset.SourceFileName,
        dataset.CreatedByUserId,
        dataset.CreatedAt,
        dataset.UpdatedAt,
        dataset.Versions
            .OrderByDescending(v => v.VersionNumber)
            .Select(DatasetVersionSummaryResponse.From)
            .ToList());
}

public sealed record DatasetVersionSummaryResponse(
    Guid Id,
    int VersionNumber,
    string SheetName,
    int RowCount,
    int ColumnCount,
    int QualityScore,
    DateTimeOffset CreatedAt)
{
    public static DatasetVersionSummaryResponse From(DatasetVersion version) => new(
        version.Id,
        version.VersionNumber,
        version.SheetName,
        version.RowCount,
        version.ColumnCount,
        version.QualityScore,
        version.CreatedAt);
}

public sealed record DashboardSummaryResponse(
    Guid Id,
    Guid DatasetVersionId,
    string Title,
    string Subtitle,
    string Status,
    int VersionNumber,
    DateTimeOffset CreatedAt,
    DateTimeOffset? PublishedAt)
{
    public static DashboardSummaryResponse From(Dashboard dashboard) => new(
        dashboard.Id,
        dashboard.DatasetVersionId,
        dashboard.Title,
        dashboard.Subtitle,
        dashboard.Status.ToString(),
        dashboard.VersionNumber,
        dashboard.CreatedAt,
        dashboard.PublishedAt);
}

public sealed record DashboardRevisionResponse(
    int VersionNumber,
    bool IsPublished,
    Guid CreatedByUserId,
    DateTimeOffset CreatedAt);

public sealed record DashboardResponse(
    Guid Id,
    Guid DatasetVersionId,
    string Title,
    string Subtitle,
    string? PrimaryTemporalDimensionKey,
    string Status,
    int VersionNumber,
    Guid CreatedByUserId,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    DateTimeOffset? PublishedAt,
    Guid? PublishedByUserId,
    IReadOnlyList<DashboardSectionResponse> Sections,
    IReadOnlyList<DashboardFilterResponse> Filters,
    IReadOnlyList<DashboardInsightResponse> Insights)
{
    public static DashboardResponse From(Dashboard dashboard) => new(
        dashboard.Id,
        dashboard.DatasetVersionId,
        dashboard.Title,
        dashboard.Subtitle,
        dashboard.PrimaryTemporalDimensionKey,
        dashboard.Status.ToString(),
        dashboard.VersionNumber,
        dashboard.CreatedByUserId,
        dashboard.CreatedAt,
        dashboard.UpdatedAt,
        dashboard.PublishedAt,
        dashboard.PublishedByUserId,
        dashboard.Sections
            .OrderBy(s => s.Ordinal)
            .Select(DashboardSectionResponse.From)
            .ToList(),
        dashboard.Filters
            .OrderBy(f => f.Ordinal)
            .Select(DashboardFilterResponse.From)
            .ToList(),
        dashboard.Insights
            .OrderBy(i => i.Ordinal)
            .Select(DashboardInsightResponse.From)
            .ToList());
}

public sealed record DashboardSectionResponse(
    Guid Id,
    int Ordinal,
    string Title,
    string? Description,
    IReadOnlyList<DashboardWidgetResponse> Widgets)
{
    public static DashboardSectionResponse From(DashboardSectionEntity section) => new(
        section.Id,
        section.Ordinal,
        section.Title,
        section.Description,
        section.Widgets
            .OrderBy(w => w.Ordinal)
            .Select(DashboardWidgetResponse.From)
            .ToList());
}

public sealed record DashboardWidgetResponse(
    Guid Id,
    int Ordinal,
    string Title,
    string Kind,
    string? DimensionKey,
    string Rationale,
    IReadOnlyList<string> MetricKeys,
    IReadOnlyList<DashboardWidgetValueResponse> Values)
{
    public static DashboardWidgetResponse From(DashboardWidgetEntity widget) => new(
        widget.Id,
        widget.Ordinal,
        widget.Title,
        widget.Kind,
        widget.DimensionKey,
        widget.Rationale,
        widget.Metrics
            .OrderBy(m => m.Ordinal)
            .Select(m => m.MetricKey)
            .ToList(),
        widget.Values
            .OrderBy(v => v.Ordinal)
            .Select(DashboardWidgetValueResponse.From)
            .ToList());
}

public sealed record DashboardWidgetValueResponse(
    string MetricKey,
    string? DimensionValue,
    DateTimeOffset? PeriodStart,
    decimal Value,
    long RecordCount)
{
    public static DashboardWidgetValueResponse From(WidgetDataPointEntity point) => new(
        point.MetricKey,
        point.DimensionValue,
        point.PeriodStart,
        point.Value,
        point.RecordCount);
}

public sealed record DashboardFilterResponse(
    int Ordinal,
    string Label,
    string? DimensionKey,
    string? MetricKey,
    string Control,
    bool IsGlobal)
{
    public static DashboardFilterResponse From(DashboardFilterEntity filter) => new(
        filter.Ordinal,
        filter.Label,
        filter.DimensionKey,
        filter.MetricKey,
        filter.Control,
        filter.IsGlobal);
}

public sealed record DashboardInsightResponse(
    int Ordinal,
    string Title,
    string Detail,
    string Severity)
{
    public static DashboardInsightResponse From(DashboardInsightEntity insight) => new(
        insight.Ordinal,
        insight.Title,
        insight.Detail,
        insight.Severity);
}
