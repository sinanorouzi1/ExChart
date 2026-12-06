using System.Security.Cryptography;
using System.Text.Json.Serialization;
using ExChart.Analytics;
using ExChart.Analytics.Ingestion;
using ExChart.Api.Endpoints;
using ExChart.Api.Identity;
using ExChart.Infrastructure;
using ExChart.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddSingleton<AnalysisPipeline>();

var postgresConnectionString = builder.Configuration.GetConnectionString("Postgres");
var persistenceEnabled = !string.IsNullOrWhiteSpace(postgresConnectionString);
var usedEphemeralSigningKey = false;

if (persistenceEnabled)
{
    // A configured key is mandatory outside Development. Inside Development an ephemeral key keeps
    // the host runnable, at the cost of invalidating tokens on restart; it is logged loudly.
    var signingKey = builder.Configuration["Auth:SigningKey"];
    if (string.IsNullOrWhiteSpace(signingKey))
    {
        if (!builder.Environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                "Auth:SigningKey must be configured with at least 32 characters before the API can start.");
        }

        signingKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        builder.Configuration["Auth:SigningKey"] = signingKey;
        usedEphemeralSigningKey = true;
    }

    builder.Services.AddExChartPersistence(postgresConnectionString!);
    builder.Services.AddExChartIdentity(builder.Configuration);

    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer();
    builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
        .Configure<AccessTokenService>((options, tokens) =>
        {
            options.MapInboundClaims = false;
            options.TokenValidationParameters = tokens.CreateValidationParameters();
        });

    builder.Services.AddAuthorization(options =>
    {
        options.AddPolicy(AuthPolicies.DataRead, policy =>
            policy.RequireClaim("role", AuthPolicies.Readers));
        options.AddPolicy(AuthPolicies.DataWrite, policy =>
            policy.RequireClaim("role", AuthPolicies.Writers));
        options.AddPolicy(AuthPolicies.OrganizationManage, policy =>
            policy.RequireClaim("role", AuthPolicies.Administrators));
    });
}
else
{
    builder.Services.AddAuthorization();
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

if (usedEphemeralSigningKey)
{
    LoggerMessage.Define(
        LogLevel.Warning,
        new EventId(2, "EphemeralSigningKey"),
        "Auth:SigningKey is not configured. Using an ephemeral development key; " +
        "all issued tokens become invalid when the process restarts.")(app.Logger, null);
}

if (persistenceEnabled)
{
    app.UseAuthentication();
    app.UseMiddleware<TenantResolutionMiddleware>();
    app.UseAuthorization();
}

app.MapGet("/", () => Results.Text(
    persistenceEnabled
        ? "ExChart API. Workbook analysis: POST /api/v1/imports/analyze. " +
          "Accounts: POST /api/v1/auth/register, POST /api/v1/auth/login. " +
          "Persisted imports, datasets and dashboards require a bearer token."
        : "ExChart API. Milestone scope: workbook analysis (POST /api/v1/imports/analyze). " +
          "Configure ConnectionStrings:Postgres to enable accounts and persistence.",
    "text/plain"));

app.MapGet("/api/v1/health", () => Results.Ok(new
{
    status = "healthy",
    persistence = persistenceEnabled,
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

if (persistenceEnabled)
{
    app.MapAuthEndpoints();
    app.MapDataEndpoints();
}

app.Run();

public partial class Program;
