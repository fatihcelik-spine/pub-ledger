using PubLedger.Core.Shared;
using Xunit;

namespace PubLedger.Core.Tests;

[Trait("BR", "BR-10")]
public class NamesTests
{
    [Theory]
    [InlineData("  Beyaz   Rom ", "Beyaz Rom")]
    [InlineData("Beyaz\t\u00A0Rom\r\n", "Beyaz Rom")]
    [InlineData("Beyaz\0Rom", "Beyaz Rom")]
    [InlineData("Beyaz\uFFFERom", "Beyaz Rom")]
    [InlineData("s\u0327eker", "\u015Feker")]
    [InlineData("LİMON suyu", "LİMON suyu")]
    [InlineData("\uFEFFBeyaz\u200BRom\u200B", "Beyaz Rom")]
    [InlineData(" \t ", "")]
    [InlineData("\u200B\uFEFF", "")]
    [InlineData(null, "")]
    public void Clean_Always_LeavesSingleSpacesAndTypedLetters(string? typed, string expected) =>
        Assert.Equal(expected, Names.Clean(typed));

    [Theory]
    [InlineData("limon", "LİMON")]
    [InlineData("Limon", " limon ")]
    [InlineData("ılık", "ILIK")]
    [InlineData("şeker", "S\u0327EKER")]
    [InlineData("beyaz rom", "Beyaz  Rom")]
    [InlineData("limon", "Limon\u200B")]
    public void Key_WithSpellingDifferences_IsTheSame(string first, string second) =>
        Assert.Equal(Names.Key(first), Names.Key(second));

    [Theory]
    [InlineData("ılık", "ilik")]
    [InlineData("LIMON", "limon")]
    [InlineData("Beyaz Rom", "BeyazRom")]
    [InlineData("Cin", "Çin")]
    public void Key_WithDifferentNames_Differs(string first, string second) =>
        Assert.NotEqual(Names.Key(first), Names.Key(second));
}
