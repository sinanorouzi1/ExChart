using ExChart.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ExChart.Infrastructure.Persistence;

/// <summary>Design-time factory used by `dotnet ef`. It needs a connection string, never a running app.</summary>
public sealed class ExChartDbContextFactory : IDesignTimeDbContextFactory<ExChartDbContext>
{
    public ExChartDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("EXCHART_POSTGRES")
            ?? "Host=127.0.0.1;Port=5432;Database=exchart;Username=postgres";

        var options = new DbContextOptionsBuilder<ExChartDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsAssembly(
                typeof(ExChartDbContext).Assembly.GetName().Name))
            .UseSnakeCaseNamingConvention()
            .Options;

        return new ExChartDbContext(options, new TenantContext());
    }
}
