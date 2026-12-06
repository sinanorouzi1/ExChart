using ExChart.TestSupport;
using Npgsql;
using Xunit;

namespace ExChart.Persistence.Tests;

/// <summary>
/// Proves the database denies cross-tenant access on its own. The connection switches to a
/// non-owner, non-superuser role, so entity query filters play no part: only the RLS policies and
/// the session setting the application publishes decide what is visible.
/// </summary>
[Collection(PostgresCollectionDefinition.Name)]
public sealed class RowLevelSecurityTests(PostgresDatabaseFixture fixture) : PersistenceTestBase(fixture)
{
    [Fact]
    public async Task PoliciesHideOtherOrganisationsAndRejectForeignWrites()
    {
        var (userA, orgA) = await CreateTenantAsync("rls-a");
        var (userB, orgB) = await CreateTenantAsync("rls-b");
        await ImportAsync(orgA, userA);
        await ImportAsync(orgB, userB);

        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync();
        await ExecuteAsync(connection, $"SET ROLE {PostgresDatabaseFixture.ApplicationRole}");

        Assert.Equal(0, await CountAsync(connection, "SELECT count(*) FROM datasets"));
        Assert.Equal(0, await CountAsync(connection, "SELECT count(*) FROM dashboards"));

        await SetTenantAsync(connection, orgA);
        Assert.Equal(1, await CountAsync(connection, "SELECT count(*) FROM datasets"));
        Assert.Equal(1, await CountAsync(connection, "SELECT count(*) FROM dashboards"));
        Assert.Equal(orgA, await GuidScalarAsync(connection, "SELECT DISTINCT organization_id FROM datasets"));

        await SetTenantAsync(connection, orgB);
        Assert.Equal(1, await CountAsync(connection, "SELECT count(*) FROM datasets"));
        Assert.Equal(orgB, await GuidScalarAsync(connection, "SELECT DISTINCT organization_id FROM datasets"));

        await SetTenantAsync(connection, orgA);
        var foreign = await Assert.ThrowsAsync<PostgresException>(() =>
            InsertDatasetAsync(connection, orgB, userB));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, foreign.SqlState);

        await InsertDatasetAsync(connection, orgA, userA);
        Assert.Equal(2, await CountAsync(connection, "SELECT count(*) FROM datasets"));
    }

    private static async Task SetTenantAsync(NpgsqlConnection connection, Guid organizationId)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT set_config('app.organization_id', @tenant, false)";
        command.Parameters.AddWithValue("tenant", organizationId.ToString());
        await command.ExecuteScalarAsync();
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<long> CountAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private static async Task<Guid> GuidScalarAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return (Guid)(await command.ExecuteScalarAsync())!;
    }

    private static async Task InsertDatasetAsync(
        NpgsqlConnection connection,
        Guid organizationId,
        Guid userId)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO datasets (id, organization_id, name, source_file_name,
                created_by_user_id, created_at, updated_at)
            VALUES (@id, @org, 'rls probe', 'probe.csv', @user, now(), now())
            """;
        command.Parameters.AddWithValue("id", Guid.CreateVersion7());
        command.Parameters.AddWithValue("org", organizationId);
        command.Parameters.AddWithValue("user", userId);
        await command.ExecuteNonQueryAsync();
    }
}
