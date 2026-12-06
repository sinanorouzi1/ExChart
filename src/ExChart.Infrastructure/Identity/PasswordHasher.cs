using System.Security.Cryptography;

namespace ExChart.Infrastructure.Identity;

/// <summary>
/// PBKDF2-SHA256 password hashing. The stored format is self-describing
/// (<c>pbkdf2-sha256$iterations$salt$key</c>) so the iteration count can be raised later without
/// invalidating existing hashes.
/// </summary>
public sealed class PasswordHasher
{
    private const string Prefix = "pbkdf2-sha256";
    private const int SaltBytes = 16;
    private const int KeyBytes = 32;
    private const int Iterations = 210_000;
    private const int MinimumIterations = 10_000;
    private const int MaximumIterations = 1_000_000;

    /// <summary>Public password policy, shared by the API and the tests.</summary>
    public const int MinimumPasswordLength = 12;

    public const int MaximumPasswordLength = 128;

    public string Hash(string password)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);

        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeyBytes);
        return $"{Prefix}${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(key)}";
    }

    public bool Verify(string password, string storedHash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(storedHash))
        {
            return false;
        }

        var parts = storedHash.Split('$');
        if (parts.Length != 4 || !string.Equals(parts[0], Prefix, StringComparison.Ordinal))
        {
            return false;
        }

        if (!int.TryParse(parts[1], out var iterations))
        {
            return false;
        }

        if (iterations is < MinimumIterations or > MaximumIterations)
        {
            return false;
        }

        byte[] salt;
        byte[] expected;
        try
        {
            salt = Convert.FromBase64String(parts[2]);
            expected = Convert.FromBase64String(parts[3]);
        }
        catch (FormatException)
        {
            return false;
        }

        if (salt.Length < 8 || expected.Length < 16)
        {
            return false;
        }

        var actual = Rfc2898DeriveBytes.Pbkdf2(
            password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    /// <summary>
    /// A fixed hash verified for unknown accounts so a missing user costs the same PBKDF2 work as a
    /// wrong password and response timing does not reveal account existence.
    /// </summary>
    public string DummyHash { get; } = CreateDummyHash();

    private static string CreateDummyHash()
    {
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var key = Rfc2898DeriveBytes.Pbkdf2(
            "exchart-dummy-password-value", salt, Iterations, HashAlgorithmName.SHA256, KeyBytes);
        return $"{Prefix}${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(key)}";
    }
}
