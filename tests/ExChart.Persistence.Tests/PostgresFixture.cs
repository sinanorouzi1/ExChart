using ExChart.Infrastructure.Persistence;
using ExChart.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace ExChart.Persistence.Tests;

/// <summary>
/// Provisions a throwaway database per test run, applies the real migrations, and drops it
/// afterwards. Set EXCHART_TEST_POSTGRES to point at a server; the default matches the documented
/// local development instance.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly string _baseConnectionString =
        Environment.GetEnvironmentVariable("EXCHART_TEST_POSTGRES")
        ?? "Host=127.0.0.1;Port=5432;Database=postgres;Username=postgres";

    private string _databaseName = string.Empty;

    public DbContextOptions<ExChartDbContext> Options { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        _databaseName = $"exchart_test_{Guid.NewGuid():N}";
        await ExecuteOnMaintenanceDatabaseAsync($"CREATE DATABASE \"{_databaseName}\"");

        var options = new DbContextOptionsBuilder<ExChartDbContext>()
            .UseNpgsql(DatabaseConnectionString(_databaseName), npgsql => npgsql.MigrationsAssembly(
                typeof(ExChartDbContext).Assembly.GetName().Name))
            .UseSnakeCaseNamingConvention();

        if (Environment.GetEnvironmentVariable("EXCHART_SQL_LOG") == "1")
        {
            options.LogTo(Console.WriteLine, Microsoft.Extensions.Logging.LogLevel.Information)
                .EnableSensitiveDataLogging();
        }

        Options = options.Options;

        await using var db = CreateContext(Guid.Empty);
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        await ExecuteOnMaintenanceDatabaseAsync($"DROP DATABASE IF EXISTS \"{_databaseName}\" WITH (FORCE)");
    }

    public ExChartDbContext CreateContext(Guid organizationId) =>
        new(Options, new TenantContext { OrganizationId = organizationId });

    private async Task ExecuteOnMaintenanceDatabaseAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(DatabaseConnectionString("postgres"));
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    private string DatabaseConnectionString(string database) =>
        new NpgsqlConnectionStringBuilder(_baseConnectionString) { Database = database }.ConnectionString;
}

[CollectionDefinition(Name)]
public sealed class PostgresCollectionDefinition : ICollectionFixture<PostgresFixture>
{
    public const string Name = "postgres";
}
