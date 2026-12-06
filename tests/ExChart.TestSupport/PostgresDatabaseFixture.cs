using ExChart.Infrastructure.Persistence;
using ExChart.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace ExChart.TestSupport;

/// <summary>
/// Provisions a throwaway database per test run, applies the real migrations, and drops it
/// afterwards. Set EXCHART_TEST_POSTGRES to point at a server; the default matches the documented
/// local development instance.
/// </summary>
public sealed class PostgresDatabaseFixture : IAsyncLifetime
{
    private readonly string _baseConnectionString =
        Environment.GetEnvironmentVariable("EXCHART_TEST_POSTGRES")
        ?? "Host=127.0.0.1;Port=5432;Database=postgres;Username=postgres";

    /// <summary>Non-owner, non-superuser role used to prove RLS policies actually apply.</summary>
    public const string ApplicationRole = "exchart_rls_app";

    private string _databaseName = string.Empty;

    public DbContextOptions<ExChartDbContext> Options { get; private set; } = null!;

    /// <summary>Connection string for the migrated throwaway database.</summary>
    public string ConnectionString => DatabaseConnectionString(_databaseName);

    public async Task InitializeAsync()
    {
        _databaseName = $"exchart_test_{Guid.NewGuid():N}";
        await ExecuteOnMaintenanceDatabaseAsync($"CREATE DATABASE \"{_databaseName}\"");

        var options = new DbContextOptionsBuilder<ExChartDbContext>()
            .UseNpgsql(ConnectionString, npgsql => npgsql.MigrationsAssembly(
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

        await ProvisionApplicationRoleAsync();
    }

    /// <summary>
    /// Creates the role an application deployment would use (no superuser, no table ownership) and
    /// grants it data access, so tests can SET ROLE and observe the row-level security policies.
    /// </summary>
    private async Task ProvisionApplicationRoleAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            DO $$
            BEGIN
                IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = '{ApplicationRole}') THEN
                    CREATE ROLE {ApplicationRole} NOLOGIN;
                END IF;
            END $$;
            GRANT USAGE ON SCHEMA public TO {ApplicationRole};
            GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO {ApplicationRole};
            """;
        await command.ExecuteNonQueryAsync();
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

