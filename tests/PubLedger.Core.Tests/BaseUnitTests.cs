using PubLedger.Core.Inventory;
using Xunit;

namespace PubLedger.Core.Tests;

[Trait("BR", "BR-10")]
public class BaseUnitTests
{
    [Fact]
    public void Symbols_Always_AreExactlyMlGAndPiece() => Assert.Equal(["ml", "g", "adet"], BaseUnits.Symbols);

    [Fact]
    public void Parse_WithEverySymbol_ReturnsItsUnit() =>
        Assert.All(Enum.GetValues<BaseUnit>(), unit => Assert.Equal(unit, BaseUnits.Parse(unit.Symbol())));

    [Theory]
    [InlineData("kg")]
    [InlineData("ML")]
    [InlineData("0")]
    [InlineData("")]
    [InlineData(null)]
    public void Parse_WithAnythingElse_ReturnsNull(string? symbol) => Assert.Null(BaseUnits.Parse(symbol));
}
