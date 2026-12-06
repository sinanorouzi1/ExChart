using ExChart.Analytics;
using ExChart.Infrastructure.Importing;
using ExChart.Infrastructure.Persistence;
using ExChart.Infrastructure.Repositories;
using ExChart.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ExChart.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    /// <summary>
    /// Registers the transactional store and tenant-scoped repositories. The analysis engine must be
    /// registered separately because it is stateless and has no infrastructure dependency.
    /// </summary>
    public static IServiceCollection AddExChartPersistence(
        this IServiceCollection services,
        string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<ExChartDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsAssembly(
                typeof(ExChartDbContext).Assembly.GetName().Name))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<ITenantContext, TenantContext>();
        services.AddScoped<IDatasetRepository, DatasetRepository>();
        services.AddScoped<IImportJobRepository, ImportJobRepository>();
        services.AddScoped<IDashboardRepository, DashboardRepository>();
        services.AddScoped<WorkbookImportService>();
        services.TryAddAnalysisPipeline();

        return services;
    }

    private static void TryAddAnalysisPipeline(this IServiceCollection services)
    {
        if (services.All(d => d.ServiceType != typeof(AnalysisPipeline)))
        {
            services.AddSingleton<AnalysisPipeline>();
        }
    }
}
