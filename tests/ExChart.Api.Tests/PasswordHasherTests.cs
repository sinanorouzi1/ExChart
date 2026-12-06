using ExChart.Infrastructure.Identity;
using Xunit;

namespace ExChart.Api.Tests;

public sealed class PasswordHasherTests
{
    private readonly PasswordHasher _hasher = new();

    [Fact]
    public void VerifyAcceptsTheCorrectPasswordAndRejectsOthers()
    {
        var hash = _hasher.Hash("Correct-Horse-Battery-9");

        Assert.True(_hasher.Verify("Correct-Horse-Battery-9", hash));
        Assert.False(_hasher.Verify("correct-horse-battery-9", hash));
        Assert.False(_hasher.Verify(string.Empty, hash));
    }

    [Fact]
    public void HashesAreSaltedSoTheSamePasswordProducesDifferentValues()
    {
        var first = _hasher.Hash("Correct-Horse-Battery-9");
        var second = _hasher.Hash("Correct-Horse-Battery-9");

        Assert.NotEqual(first, second);
        Assert.StartsWith("pbkdf2-sha256$210000$", first);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-hash")]
    [InlineData("pbkdf2-sha256$1000$abc$def")]
    [InlineData("pbkdf2-sha256$210000$not-base64$not-base64")]
    [InlineData("md5$210000$abc$def")]
    public void MalformedHashesNeverVerify(string storedHash)
    {
        Assert.False(_hasher.Verify("Correct-Horse-Battery-9", storedHash));
    }
}
