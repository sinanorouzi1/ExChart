using ExChart.Infrastructure.Identity;
using ExChart.TestSupport;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace ExChart.Api.Tests;

public sealed class ApiFactory(PostgresDatabaseFixture database) : WebApplicationFactory<Program>
{
    public const string SigningKey =
        "exchart-tests-signing-key-0123456789-abcdefghijklmnopqrstuvwxyz";

    public CapturingEmailSender Emails { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment("Testing");
        builder.ConfigureTestServices(services =>
            services.AddSingleton<IEmailSender>(Emails));
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Postgres"] = database.ConnectionString,
                ["Auth:SigningKey"] = SigningKey,
                ["Auth:Issuer"] = "exchart-tests",
                ["Auth:Audience"] = "exchart-tests",
            }));
    }
}

/// <summary>
/// Owns the throwaway database and the API host so both live for the whole collection. xUnit does
/// not inject one collection fixture into another, so they are composed here.
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    private readonly PostgresDatabaseFixture _database = new();

    public PostgresDatabaseFixture Database => _database;

    public ApiFactory Factory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();

        // WebApplicationBuilder reads environment variables before Program's own configuration
        // calls; setting them here is what makes the real host see the test database and key.
        Environment.SetEnvironmentVariable("ConnectionStrings__Postgres", _database.ConnectionString);
        Environment.SetEnvironmentVariable("Auth__SigningKey", ApiFactory.SigningKey);
        Environment.SetEnvironmentVariable("Auth__Issuer", "exchart-tests");
        Environment.SetEnvironmentVariable("Auth__Audience", "exchart-tests");
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Testing");

        Factory = new ApiFactory(_database);
    }

    public async Task DisposeAsync()
    {
        Factory.Dispose();
        await _database.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollectionDefinition : ICollectionFixture<ApiFixture>
{
    public const string Name = "api";
}
