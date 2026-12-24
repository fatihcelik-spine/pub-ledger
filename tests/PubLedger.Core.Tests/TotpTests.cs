using System.Text;
using PubLedger.Core.Shared;
using Xunit;

namespace PubLedger.Core.Tests;

public class TotpTests
{
    private static readonly byte[] _key = Encoding.ASCII.GetBytes("12345678901234567890");
    private static readonly DateTimeOffset _now = new(2026, 12, 17, 20, 0, 10, TimeSpan.Zero);

    // RFC 6238, Ek B (SHA-1); 8 haneli değerlerin son 6 hanesi.
    [Theory]
    [InlineData(59, "287082")]
    [InlineData(1111111109, "081804")]
    [InlineData(1111111111, "050471")]
    [InlineData(1234567890, "005924")]
    [InlineData(2000000000, "279037")]
    [InlineData(20000000000, "353130")]
    public void CodeAt_WithRfcVectors_ReturnsThePublishedCode(long unixSeconds, string expected) =>
        Assert.Equal(expected, Totp.CodeAt(_key, Totp.StepAt(DateTimeOffset.FromUnixTimeSeconds(unixSeconds))));

    [Theory]
    [InlineData(-2, false)]
    [InlineData(-1, true)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void FindStep_AroundTheCurrentStep_AcceptsOnlyTheNeighbours(int offset, bool accepted)
    {
        var step = Totp.StepAt(_now) + offset;

        Assert.Equal(accepted ? step : null, Totp.FindStep(_key, Totp.CodeAt(_key, step), _now, null));
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void FindStep_AfterAnAcceptedCode_RejectsItAndOlderOnes(int offset, bool accepted)
    {
        var current = Totp.StepAt(_now);

        var found = Totp.FindStep(_key, Totp.CodeAt(_key, current + offset), _now, lastAccepted: current);

        Assert.Equal(accepted, found is not null);
    }

    [Fact]
    public void FindStep_WithSpaces_IgnoresThem()
    {
        var code = Totp.CodeAt(_key, Totp.StepAt(_now));

        Assert.NotNull(Totp.FindStep(_key, $" {code[..3]} {code[3..]} ", _now, null));
    }

    [Theory]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("abcdef")]
    [InlineData("1234567")]
    public void FindStep_WithMalformedCode_ReturnsNull(string code) =>
        Assert.Null(Totp.FindStep(_key, code, _now, null));

    // RFC 4648, bölüm 10 (dolgusuz).
    [Theory]
    [InlineData("", "")]
    [InlineData("f", "MY")]
    [InlineData("fo", "MZXQ")]
    [InlineData("foob", "MZXW6YQ")]
    [InlineData("foobar", "MZXW6YTBOI")]
    public void ToBase32_WithRfcVectors_ReturnsThePublishedText(string text, string expected) =>
        Assert.Equal(expected, Totp.ToBase32(Encoding.ASCII.GetBytes(text)));

    [Fact]
    public void NewKey_Always_IsRandomAnd160Bits()
    {
        Assert.Equal(20, Totp.NewKey().Length);
        Assert.NotEqual(Totp.NewKey(), Totp.NewKey());
    }
}
