using Xunit;

namespace PubLedger.Web.Tests;

[Collection(PostgresGroup.Name)]
[Trait("Category", "Integration")]
public class SecretStorageTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData("")]
    [InlineData("/olmayan/anahtarlik")]
    public async Task Server_WithoutKeyRingDirectory_DoesNotStart(string keyRing)
    {
        await using var app = new AppFactory(await postgres.CreateMigratedDatabaseAsync(), keyRing: keyRing);

        var exception = Assert.ThrowsAny<Exception>(app.CreateBrowser);

        Assert.Contains("KeyRing:Path", exception.ToString(), StringComparison.Ordinal);
    }
}
