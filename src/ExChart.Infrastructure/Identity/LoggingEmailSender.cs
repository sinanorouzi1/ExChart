using Microsoft.Extensions.Logging;

namespace ExChart.Infrastructure.Identity;

/// <summary>
/// Development and single-node default. Logs the complete message (including links) at information
/// level so the flow is usable without a provider, and makes the gap explicit in the log line.
/// </summary>
public sealed class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    private static readonly Action<ILogger, string, string, string, Exception?> EmailLogged =
        LoggerMessage.Define<string, string, string>(
            LogLevel.Information,
            new EventId(1, "EmailLogged"),
            "No email provider is configured. Message for {To} with subject '{Subject}': {Body}");

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        EmailLogged(logger, message.To, message.Subject, message.Body, null);
        return Task.CompletedTask;
    }
}
