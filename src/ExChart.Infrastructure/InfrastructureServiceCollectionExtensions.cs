using ExChart.Analytics;
using ExChart.Infrastructure.Identity;
using ExChart.Infrastructure.Importing;
using ExChart.Infrastructure.Persistence;
using ExChart.Infrastructure.Repositories;
using ExChart.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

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

        services.AddScoped<TenantConnectionInterceptor>();
        services.AddScoped<TenantCommandInterceptor>();

        services.AddDbContext<ExChartDbContext>((provider, options) => options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsAssembly(
                typeof(ExChartDbContext).Assembly.GetName().Name))
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(
                provider.GetRequiredService<TenantConnectionInterceptor>(),
                provider.GetRequiredService<TenantCommandInterceptor>()));

        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(provider => provider.GetRequiredService<TenantContext>());
        services.AddScoped<IDatasetRepository, DatasetRepository>();
        services.AddScoped<IImportJobRepository, ImportJobRepository>();
        services.AddScoped<IDashboardRepository, DashboardRepository>();
        services.AddScoped<WorkbookImportService>();
        services.AddScoped<Dashboards.DashboardStudioService>();
        services.TryAddAnalysisPipeline();

        return services;
    }

    /// <summary>
    /// Registers password hashing, token issuance and the identity operations. Requires the
    /// persistence registration because identities, memberships and refresh tokens live in PostgreSQL.
    /// </summary>
    public static IServiceCollection AddExChartIdentity(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<AuthOptions>()
            .Bind(configuration.GetSection(AuthOptions.SectionName))
            .Validate(options =>
            {
                try
                {
                    options.Validate();
                    return true;
                }
                catch (InvalidOperationException)
                {
                    return false;
                }
            }, "Auth configuration is invalid: a signing key of at least 32 characters is required.")
            .ValidateOnStart();

        services.AddOptions<AppOptions>()
            .Bind(configuration.GetSection(AppOptions.SectionName))
            .Validate(options =>
            {
                try
                {
                    options.Validate();
                    return true;
                }
                catch (InvalidOperationException)
                {
                    return false;
                }
            }, "App configuration is invalid: PublicUrl must be absolute and the token lifetimes must be in range.")
            .ValidateOnStart();

        services.AddOptions<EmailOptions>()
            .Bind(configuration.GetSection(EmailOptions.SectionName))
            .Validate(options =>
            {
                try
                {
                    options.Validate();
                    return true;
                }
                catch (InvalidOperationException)
                {
                    return false;
                }
            }, "Email configuration is invalid.")
            .ValidateOnStart();

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<PasswordHasher>();
        services.AddSingleton<AccessTokenService>();
        var emailOptions = configuration.GetSection(EmailOptions.SectionName).Get<EmailOptions>() ?? new EmailOptions();
        if (!string.IsNullOrWhiteSpace(emailOptions.Host))
        {
            services.AddSingleton<IEmailSender, SmtpEmailSender>();
        }
        else
        {
            services.TryAddSingleton<IEmailSender, LoggingEmailSender>();
        }
        services.AddScoped<AuthService>();
        services.AddScoped<AccountLifecycleService>();
        services.AddScoped<OrganizationAdministrationService>();
        services.AddHostedService<RefreshTokenCleanupService>();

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
