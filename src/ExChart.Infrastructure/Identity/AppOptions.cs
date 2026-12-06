namespace ExChart.Infrastructure.Identity;

/// <summary>Public HTTP origin used to build links in outbound email.</summary>
public sealed class AppOptions
{
    public const string SectionName = "App";

    public string PublicUrl { get; set; } = "http://localhost:3000";

    public int EmailVerificationHours { get; set; } = 24;

    public int PasswordResetMinutes { get; set; } = 60;

    public void Validate()
    {
        if (!Uri.TryCreate(PublicUrl, UriKind.Absolute, out _))
        {
            throw new InvalidOperationException("App:PublicUrl must be an absolute URL.");
        }

        if (EmailVerificationHours is < 1 or > 168)
        {
            throw new InvalidOperationException("App:EmailVerificationHours must be between 1 and 168.");
        }

        if (PasswordResetMinutes is < 5 or > 1440)
        {
            throw new InvalidOperationException("App:PasswordResetMinutes must be between 5 and 1440.");
        }
    }
}
