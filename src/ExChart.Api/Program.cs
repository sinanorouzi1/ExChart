using System.Text.Json.Serialization;
using ExChart.Analytics;
using ExChart.Analytics.Ingestion;
using ExChart.Infrastructure;
using Microsoft.AspNetCore.Http.Features;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddSingleton<AnalysisPipeline>();

// Persistence is opt-in until the identity layer can resolve a tenant and user. Registering it
// without authentication would create an unscoped, unauthorised write surface.
var postgresConnectionString = builder.Configuration.GetConnectionString("Postgres");
if (!string.IsNullOrWhiteSpace(postgresConnectionString))
{
    builder.Services.AddExChartPersistence(postgresConnectionString);
}
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    options.SerializerOptions.WriteIndented = true;
});
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 64L * 1024 * 1024;
});
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 64L * 1024 * 1024;
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapGet("/", () => Results.Text(
    "ExChart API. Milestone scope: workbook analysis (POST /api/v1/imports/analyze). " +
    "Authentication, persistence and dashboards are not implemented yet.",
    "text/plain"));

app.MapGet("/api/v1/health", () => Results.Ok(new
{
    status = "healthy",
    utc = DateTimeOffset.UtcNow,
}));

app.MapPost("/api/v1/imports/analyze", async (
    HttpRequest request,
    AnalysisPipeline pipeline,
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

    using var buffer = new MemoryStream();
    await file.CopyToAsync(buffer, cancellationToken);
    buffer.Position = 0;

    try
    {
        var result = pipeline.Analyze(buffer, file.FileName, form["sheet"].FirstOrDefault(), cancellationToken);
        return Results.Ok(result);
    }
    catch (IngestionException ex)
    {
        return Results.Problem(
            title: "The workbook could not be analysed",
            detail: ex.Message,
            statusCode: StatusCodes.Status422UnprocessableEntity);
    }
}).DisableAntiforgery();

app.Run();
