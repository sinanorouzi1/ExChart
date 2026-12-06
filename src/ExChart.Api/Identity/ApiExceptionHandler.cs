using ExChart.Analytics.Ingestion;
using ExChart.Infrastructure.Dashboards;
using ExChart.Infrastructure.Identity;
using ExChart.Infrastructure.Importing;
using ExChart.Infrastructure.Tenancy;
using ExChart.Infrastructure.Repositories;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace ExChart.Api.Identity;

/// <summary>Maps expected domain failures onto RFC 9457 problem responses instead of full 500s.</summary>
public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    private static readonly Action<ILogger, string, int, string, Exception?> HandledFailure =
        LoggerMessage.Define<string, int, string>(
            LogLevel.Information,
            new EventId(1, "HandledFailure"),
            "Handled {ExceptionType} as {Status} ({Code}).");

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (status, code, detail) = exception switch
        {
            AuthException auth => (auth.StatusCode, auth.Code, auth.Message),
            DashboardOperationException dashboard => (
                dashboard.StatusCode, dashboard.Code, dashboard.Message),
            TenantNotResolvedException => (
                StatusCodes.Status403Forbidden,
                "tenant_unresolved",
                "No organisation context was resolved for this request."),
            CrossTenantAccessException => (
                StatusCodes.Status403Forbidden,
                "cross_tenant",
                "The requested record belongs to another organisation."),
            DatasetNotFoundException notFound => (
                StatusCodes.Status404NotFound,
                "dataset_not_found",
                notFound.Message),
            IngestionException ingestion => (
                StatusCodes.Status422UnprocessableEntity,
                "workbook_invalid",
                ingestion.Message),
            _ => (0, string.Empty, string.Empty),
        };

        if (status == 0)
        {
            return false;
        }

        HandledFailure(logger, exception.GetType().Name, status, code, null);

        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(
            new ProblemDetails
            {
                Status = status,
                Title = "Request rejected",
                Detail = detail,
                Extensions = { ["code"] = code },
            },
            cancellationToken);

        return true;
    }
}
