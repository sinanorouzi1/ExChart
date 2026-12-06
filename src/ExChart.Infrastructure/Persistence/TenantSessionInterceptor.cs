using System.Data;
using System.Data.Common;
using System.Globalization;
using ExChart.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ExChart.Infrastructure.Persistence;

/// <summary>
/// Publishes the resolved organisation to PostgreSQL as the session setting RLS policies read
/// (<c>app.organization_id</c>). With no tenant the zero GUID is set, which matches no row.
/// </summary>
internal static class TenantSession
{
    private const string SettingSql = "SELECT set_config('app.organization_id', @tenant, false)";

    public static async Task ApplyAsync(
        DbConnection connection,
        ITenantContext tenant,
        CancellationToken cancellationToken)
    {
        if (connection.State != ConnectionState.Open)
        {
            return;
        }

        await using var command = connection.CreateCommand();
        command.CommandText = SettingSql;
        var parameter = command.CreateParameter();
        parameter.ParameterName = "tenant";
        parameter.Value = CurrentTenant(tenant);
        command.Parameters.Add(parameter);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public static void Apply(DbConnection connection, ITenantContext tenant)
    {
        if (connection.State != ConnectionState.Open)
        {
            return;
        }

        using var command = connection.CreateCommand();
        command.CommandText = SettingSql;
        var parameter = command.CreateParameter();
        parameter.ParameterName = "tenant";
        parameter.Value = CurrentTenant(tenant);
        command.Parameters.Add(parameter);
        command.ExecuteNonQuery();
    }

    private static string CurrentTenant(ITenantContext tenant) =>
        (tenant.IsResolved ? tenant.OrganizationId : Guid.Empty).ToString("D", CultureInfo.InvariantCulture);
}

/// <summary>Applies the tenant setting when a pooled connection is opened.</summary>
public sealed class TenantConnectionInterceptor(ITenantContext tenant) : DbConnectionInterceptor
{
    public override async Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        await TenantSession.ApplyAsync(connection, tenant, cancellationToken);
        await base.ConnectionOpenedAsync(connection, eventData, cancellationToken);
    }

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        TenantSession.Apply(connection, tenant);
        base.ConnectionOpened(connection, eventData);
    }
}

/// <summary>
/// Re-applies the setting before every command, because a scoped context can resolve its tenant
/// after the connection was already opened (authentication runs before tenant resolution).
/// </summary>
public sealed class TenantCommandInterceptor(ITenantContext tenant) : DbCommandInterceptor
{
    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        if (command.Connection is { } connection)
        {
            await TenantSession.ApplyAsync(connection, tenant, cancellationToken);
        }

        return await base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result)
    {
        if (command.Connection is { } connection)
        {
            TenantSession.Apply(connection, tenant);
        }

        return base.ReaderExecuting(command, eventData, result);
    }

    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (command.Connection is { } connection)
        {
            await TenantSession.ApplyAsync(connection, tenant, cancellationToken);
        }

        return await base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> NonQueryExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result)
    {
        if (command.Connection is { } connection)
        {
            TenantSession.Apply(connection, tenant);
        }

        return base.NonQueryExecuting(command, eventData, result);
    }

    public override async ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<object> result,
        CancellationToken cancellationToken = default)
    {
        if (command.Connection is { } connection)
        {
            await TenantSession.ApplyAsync(connection, tenant, cancellationToken);
        }

        return await base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override InterceptionResult<object> ScalarExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<object> result)
    {
        if (command.Connection is { } connection)
        {
            TenantSession.Apply(connection, tenant);
        }

        return base.ScalarExecuting(command, eventData, result);
    }
}
