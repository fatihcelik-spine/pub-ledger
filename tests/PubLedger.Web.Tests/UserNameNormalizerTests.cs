using PubLedger.Web.Shared.Identity;
using Xunit;

namespace PubLedger.Web.Tests;

public class UserNameNormalizerTests
{
    [Theory]
    [InlineData("idil")]
    [InlineData("İdil")]
    [InlineData("IDIL")]
    [InlineData("ıdıl")]
    [InlineData("  İDİL ")]
    public void NormalizeName_AnyCaseOfTurkishI_GivesTheSameKey(string name)
    {
        Assert.Equal("IDIL", new UserNameNormalizer().NormalizeName(name));
    }

    [Fact]
    public void NormalizeName_DifferentNames_GiveDifferentKeys()
    {
        var normalizer = new UserNameNormalizer();

        Assert.NotEqual(normalizer.NormalizeName("ali"), normalizer.NormalizeName("veli"));
    }
}
