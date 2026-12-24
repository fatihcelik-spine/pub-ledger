using PubLedger.Core.Shared;
using Xunit;

namespace PubLedger.Core.Tests;

public class RecoveryCodesTests
{
    [Fact]
    public void NewSet_Always_HasTenDifferentEightyBitCodes()
    {
        var codes = RecoveryCodes.NewSet();

        Assert.Equal(10, codes.Distinct().Count());
        Assert.All(codes, code => Assert.Matches("^[A-Z2-7]{4}(-[A-Z2-7]{4}){3}$", code));
        Assert.Empty(codes.Intersect(RecoveryCodes.NewSet()));
    }

    [Theory]
    [InlineData("ABIJ-KLMN-OPQR-2345")]
    [InlineData("abij-klmn-opqr-2345")]
    [InlineData("abıjklmnopqr2345")]
    [InlineData(" ABİJ KLMN  OPQR 2345 ")]
    public void Hash_WithSpellingDifferences_IsTheSame(string typed) =>
        Assert.Equal(RecoveryCodes.Hash("ABIJKLMNOPQR2345"), RecoveryCodes.Hash(typed));

    [Fact]
    public void Hash_WithDifferentCode_Differs() =>
        Assert.NotEqual(RecoveryCodes.Hash("ABIJKLMNOPQR2345"), RecoveryCodes.Hash("ABIJKLMNOPQR2346"));
}
