namespace ExChart.Infrastructure.Identity;

public sealed record EmailMessage(string To, string Subject, string Body);

/// <summary>
/// Outbound email for verification and password reset. The shipped implementation writes the message
/// to the application log; a transactional email provider is configured by replacing this service.
/// No email is silently dropped: every message is either delivered by a provider or logged in full.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
