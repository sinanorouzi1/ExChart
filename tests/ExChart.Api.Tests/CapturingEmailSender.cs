using System.Collections.Concurrent;
using ExChart.Infrastructure.Identity;

namespace ExChart.Api.Tests;

/// <summary>Collects outbound mail so tests can follow verification and reset links.</summary>
public sealed class CapturingEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _messages = new();

    public IReadOnlyList<EmailMessage> Messages => _messages.ToArray();

    public void Clear()
    {
        while (_messages.TryDequeue(out _))
        {
        }
    }

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        _messages.Enqueue(message);
        return Task.CompletedTask;
    }

    public string LatestToken(string recipient, string subjectFragment)
    {
        var message = _messages
            .Where(m => m.To == recipient && m.Subject.Contains(subjectFragment, StringComparison.OrdinalIgnoreCase))
            .LastOrDefault()
            ?? throw new InvalidOperationException(
                $"No message for '{recipient}' with subject containing '{subjectFragment}' was captured.");

        const string marker = "token=";
        var start = message.Body.IndexOf(marker, StringComparison.Ordinal);
        if (start < 0)
        {
            throw new InvalidOperationException("The captured message does not contain a token link.");
        }

        start += marker.Length;
        var end = message.Body.IndexOfAny([' ', '\r', '\n'], start);
        return end < 0 ? message.Body[start..] : message.Body[start..end];
    }
}
