namespace ExChart.Infrastructure.Identity;

/// <summary>
/// Authentication settings. The signing key is supplied by configuration (or the user-secrets
/// store); it is never committed and never generated silently outside Development.
/// </summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public string Issuer { get; set; } = "exchart";

    public string Audience { get; set; } = "exchart-api";

    public string SigningKey { get; set; } = string.Empty;

    public int AccessTokenMinutes { get; set; } = 15;

    public int RefreshTokenDays { get; set; } = 30;

    public int MaxFailedLoginAttempts { get; set; } = 5;

    public int LockoutMinutes { get; set; } = 15;

    public string KeyId { get; set; } = "exchart-primary";

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(SigningKey) || SigningKey.Length < 32)
        {
            throw new InvalidOperationException(
                "Auth:SigningKey must be configured with at least 32 characters. " +
                "Set it in user-secrets or the Auth__SigningKey environment variable.");
        }

        if (AccessTokenMinutes is < 1 or > 240)
        {
            throw new InvalidOperationException("Auth:AccessTokenMinutes must be between 1 and 240.");
        }

        if (RefreshTokenDays is < 1 or > 365)
        {
            throw new InvalidOperationException("Auth:RefreshTokenDays must be between 1 and 365.");
        }

        if (MaxFailedLoginAttempts is < 1 or > 50)
        {
            throw new InvalidOperationException("Auth:MaxFailedLoginAttempts must be between 1 and 50.");
        }

        if (LockoutMinutes is < 1 or > 1440)
        {
            throw new InvalidOperationException("Auth:LockoutMinutes must be between 1 and 1440.");
        }
    }
}
