using ExChart.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ExChart.Infrastructure.Identity;

/// <summary>
/// Periodically removes refresh tokens that are expired or have been revoked for longer than the
/// retention window, keeping the refresh_tokens table bounded.
/// </summary>
public sealed class RefreshTokenCleanupService(
    IServiceScopeFactory scopeFactory,
    ILogger<RefreshTokenCleanupService> logger) : BackgroundService
{
    private static readonly Action<ILogger, Exception> CleanupFailed =
        LoggerMessage.Define(
            LogLevel.Error,
            new EventId(1, "CleanupFailed"),
            "Refresh token cleanup failed.");

    private static readonly Action<ILogger, int, Exception?> TokensRemoved =
        LoggerMessage.Define<int>(
            LogLevel.Information,
            new EventId(2, "TokensRemoved"),
            "Removed {Count} expired/revoked refresh tokens.");

    private static readonly TimeSpan Interval = TimeSpan.FromHours(6);
    private static readonly TimeSpan Retention = TimeSpan.FromDays(7);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CleanupAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                CleanupFailed(logger, ex);
            }

            try
            {
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task CleanupAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ExChartDbContext>();
        var cutoff = DateTimeOffset.UtcNow.Subtract(Retention);

        var deleted = await db.RefreshTokens
            .Where(t => t.ExpiresAt <= DateTimeOffset.UtcNow
                        || (t.RevokedAt != null && t.RevokedAt <= cutoff))
            .ExecuteDeleteAsync(cancellationToken);

        if (deleted > 0)
        {
            TokensRemoved(logger, deleted, null);
        }
    }
}
