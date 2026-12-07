using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ExChart.Infrastructure.Identity;

/// <summary>
/// Configuration for the SMTP email sender. When <see cref="Host"/> is empty the application
/// keeps using <see cref="LoggingEmailSender"/> so development and tests need no provider.
/// </summary>
public sealed class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>SMTP host. Empty disables SMTP and keeps the logging sender.</summary>
    public string Host { get; set; } = string.Empty;

    public int Port { get; set; } = 587;

    /// <summary>Use STARTTLS when true; implicit TLS (port 465) when false and SSL.</summary>
    public bool EnableSsl { get; set; } = true;

    public string? UserName { get; set; }

    public string? Password { get; set; }

    public string FromAddress { get; set; } = "noreply@exchart.local";

    public string FromName { get; set; } = "ExChart";

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Host))
        {
            return;
        }

        if (Port is < 1 or > 65535)
        {
            throw new InvalidOperationException("Email:Port must be between 1 and 65535.");
        }

        if (string.IsNullOrWhiteSpace(FromAddress) || !FromAddress.Contains('@'))
        {
            throw new InvalidOperationException("Email:FromAddress must be a valid address.");
        }
    }
}

/// <summary>
/// Delivers outbound email through SMTP. Credentials are never logged. This is only registered
/// when <see cref="EmailOptions.Host"/> is configured; otherwise <see cref="LoggingEmailSender"/>
/// remains the default so no message is silently dropped.
/// </summary>
public sealed class SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    private static readonly Action<ILogger, string, string, Exception?> SmtpSendFailed =
        LoggerMessage.Define<string, string>(
            LogLevel.Error,
            new EventId(1, "SmtpSendFailed"),
            "Failed to send email to {To} with subject {Subject}.");

    private readonly EmailOptions _options = options.Value;

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        using var client = new SmtpClient(_options.Host, _options.Port)
        {
            EnableSsl = _options.EnableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
        };

        if (!string.IsNullOrWhiteSpace(_options.UserName))
        {
            client.Credentials = new NetworkCredential(_options.UserName, _options.Password);
        }

        using var mail = new MailMessage
        {
            From = new MailAddress(_options.FromAddress, _options.FromName),
            Subject = message.Subject,
            Body = message.Body,
            IsBodyHtml = false,
        };
        mail.To.Add(message.To);

        try
        {
            await client.SendMailAsync(mail, cancellationToken);
        }
        catch (Exception exception)
        {
            SmtpSendFailed(logger, message.To, message.Subject, exception);
            throw;
        }
    }
}