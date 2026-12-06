using System.Security.Claims;
using ExChart.Api.Contracts;
using ExChart.Infrastructure.Dashboards;
using ExChart.Infrastructure.Identity;
using ExChart.Infrastructure.Importing;
using Microsoft.AspNetCore.RateLimiting;
using ExChart.Infrastructure.Repositories;
using Microsoft.AspNetCore.Authorization;

namespace ExChart.Api.Endpoints;

public static class DataEndpoints
{
    public static IEndpointRouteBuilder MapDataEndpoints(this IEndpointRouteBuilder app)
    {
        var data = app.MapGroup("/api/v1")
            .WithTags("Data")
            .RequireAuthorization(AuthPolicies.DataRead);

        data.MapGet("/datasets", async (
            IDatasetRepository datasets,
            CancellationToken cancellationToken) =>
        {
            var items = await datasets.ListAsync(cancellationToken);
            return Results.Ok(items.Select(d => new
            {
                d.Id,
                d.Name,
                d.SourceFileName,
                d.CreatedAt,
                d.UpdatedAt,
            }));
        });

        data.MapGet("/datasets/{id:guid}", async (
            Guid id,
            IDatasetRepository datasets,
            CancellationToken cancellationToken) =>
        {
            var dataset = await datasets.FindWithVersionsAsync(id, cancellationToken);
            return dataset is null
                ? Results.Problem(
                    title: "Dataset not found",
                    detail: $"Dataset '{id}' was not found in this organisation.",
                    statusCode: StatusCodes.Status404NotFound)
                : Results.Ok(DatasetResponse.From(dataset));
        });

        data.MapGet("/dashboards", async (
            IDashboardRepository dashboards,
            CancellationToken cancellationToken) =>
        {
            var items = await dashboards.ListAsync(cancellationToken);
            return Results.Ok(items.Select(DashboardSummaryResponse.From));
        });

        data.MapGet("/dashboards/{id:guid}", async (
            Guid id,
            IDashboardRepository dashboards,
            CancellationToken cancellationToken) =>
        {
            var dashboard = await dashboards.FindAsync(id, cancellationToken);
            return dashboard is null
                ? Results.Problem(
                    title: "Dashboard not found",
                    detail: $"Dashboard '{id}' was not found in this organisation.",
                    statusCode: StatusCodes.Status404NotFound)
                : Results.Ok(DashboardResponse.From(dashboard));
        });

        data.MapPatch("/dashboards/{id:guid}", async (
            Guid id,
            DashboardUpdateRequest request,
            ClaimsPrincipal user,
            DashboardStudioService studio,
            IDashboardRepository dashboards,
            CancellationToken cancellationToken) =>
        {
            await studio.UpdateAsync(id, CurrentUser.RequireUserId(user), request, cancellationToken);
            var updated = await dashboards.FindAsync(id, cancellationToken);
            return updated is null
                ? Results.NotFound()
                : Results.Ok(DashboardResponse.From(updated));
        }).RequireAuthorization(AuthPolicies.DashboardManage);

        data.MapPost("/dashboards/{id:guid}/publish", async (
            Guid id,
            ClaimsPrincipal user,
            DashboardStudioService studio,
            IDashboardRepository dashboards,
            CancellationToken cancellationToken) =>
        {
            await studio.PublishAsync(id, CurrentUser.RequireUserId(user), cancellationToken);
            var updated = await dashboards.FindAsync(id, cancellationToken);
            return updated is null
                ? Results.NotFound()
                : Results.Ok(DashboardResponse.From(updated));
        }).RequireAuthorization(AuthPolicies.DashboardManage);

        data.MapPost("/dashboards/{id:guid}/unpublish", async (
            Guid id,
            ClaimsPrincipal user,
            DashboardStudioService studio,
            IDashboardRepository dashboards,
            CancellationToken cancellationToken) =>
        {
            await studio.UnpublishAsync(id, CurrentUser.RequireUserId(user), cancellationToken);
            var updated = await dashboards.FindAsync(id, cancellationToken);
            return updated is null
                ? Results.NotFound()
                : Results.Ok(DashboardResponse.From(updated));
        }).RequireAuthorization(AuthPolicies.DashboardManage);

        data.MapGet("/dashboards/{id:guid}/revisions", async (
            Guid id,
            DashboardStudioService studio,
            CancellationToken cancellationToken) =>
        {
            var revisions = await studio.ListRevisionsAsync(id, cancellationToken);
            return Results.Ok(revisions.Select(r => new DashboardRevisionResponse(
                r.VersionNumber, r.IsPublished, r.CreatedByUserId, r.CreatedAt)));
        });

        data.MapGet("/dashboards/{id:guid}/revisions/{version:int}", async (
            Guid id,
            int version,
            DashboardStudioService studio,
            CancellationToken cancellationToken) =>
        {
            var snapshot = await studio.GetRevisionSnapshotAsync(id, version, cancellationToken);
            return Results.Content(snapshot, "application/json");
        });

        data.MapPost("/dashboards/{id:guid}/revisions/{version:int}/restore", async (
            Guid id,
            int version,
            ClaimsPrincipal user,
            DashboardStudioService studio,
            IDashboardRepository dashboards,
            CancellationToken cancellationToken) =>
        {
            await studio.RestoreAsync(id, version, CurrentUser.RequireUserId(user), cancellationToken);
            var updated = await dashboards.FindAsync(id, cancellationToken);
            return updated is null
                ? Results.NotFound()
                : Results.Ok(DashboardResponse.From(updated));
        }).RequireAuthorization(AuthPolicies.DashboardManage);

        data.MapGet("/imports", async (
            int? take,
            IImportJobRepository imports,
            CancellationToken cancellationToken) =>
        {
            var limit = Math.Clamp(take ?? 20, 1, 100);
            var jobs = await imports.ListRecentAsync(limit, cancellationToken);
            return Results.Ok(jobs.Select(ImportJobResponse.From));
        });

        data.MapGet("/imports/{id:guid}", async (
            Guid id,
            IImportJobRepository imports,
            CancellationToken cancellationToken) =>
        {
            var job = await imports.FindAsync(id, cancellationToken);
            return job is null
                ? Results.Problem(
                    title: "Import not found",
                    detail: $"Import '{id}' was not found in this organisation.",
                    statusCode: StatusCodes.Status404NotFound)
                : Results.Ok(ImportJobResponse.From(job));
        });

        data.MapPost("/imports", async (
            HttpRequest request,
            ClaimsPrincipal user,
            WorkbookImportService importService,
            CancellationToken cancellationToken) =>
        {
            if (!request.HasFormContentType)
            {
                return Results.Problem(
                    title: "Multipart form required",
                    detail: "Upload the workbook as multipart/form-data using the field name 'file'.",
                    statusCode: StatusCodes.Status415UnsupportedMediaType);
            }

            var form = await request.ReadFormAsync(cancellationToken);
            var file = form.Files.GetFile("file");
            if (file is null || file.Length == 0)
            {
                return Results.Problem(
                    title: "No file uploaded",
                    detail: "The 'file' field is required and must not be empty.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            Guid? datasetId = null;
            var datasetField = form["datasetId"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(datasetField))
            {
                if (!Guid.TryParse(datasetField, out var parsed) || parsed == Guid.Empty)
                {
                    return Results.Problem(
                        title: "Invalid dataset id",
                        detail: "datasetId must be a non-empty GUID.",
                        statusCode: StatusCodes.Status400BadRequest);
                }

                datasetId = parsed;
            }

            var idempotencyKey = request.Headers["Idempotency-Key"].FirstOrDefault();
            var sheet = form["sheet"].FirstOrDefault();

            await using var stream = file.OpenReadStream();
            var result = await importService.ImportAsync(
                stream,
                file.FileName,
                CurrentUser.RequireUserId(user),
                string.IsNullOrWhiteSpace(sheet) ? null : sheet,
                string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey,
                datasetId,
                cancellationToken);

            return Results.Created(
                $"/api/v1/datasets/{result.DatasetId}",
                new ImportResponse(
                    result.ImportJobId,
                    result.DatasetId,
                    result.DatasetVersionId,
                    result.DashboardId,
                    result.VersionNumber,
                    result.ReusedExisting));
        })
            .RequireAuthorization(AuthPolicies.DataWrite)
            .RequireRateLimiting("import")
            .DisableAntiforgery();

        return app;
    }
}
