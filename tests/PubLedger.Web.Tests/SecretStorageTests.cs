using System.Globalization;
using System.Net;
using System.Text;
using Npgsql;
using PubLedger.Core.Shared;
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

    [Fact]
    public async Task Database_Always_ContainsNoReadableKeyOrRecoveryCode()
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;

        var dump = await DumpAsync(app.ConnectionString);

        // Tarama gerçekten hesap satırını görüyor.
        Assert.Contains("IDIL", dump, StringComparison.Ordinal);
        Assert.Contains(RecoveryCodes.Hash(owner.RecoveryCodes[0]), dump, StringComparison.Ordinal);
        var key = owner.Phone.Key;
        string[] secrets =
        [
            owner.Phone.TypedKey,
            Totp.ToBase32(key),
            Convert.ToHexString(key),
            Convert.ToBase64String(key),
            Encoding.Latin1.GetString(key),
            .. owner.RecoveryCodes,
            .. owner.RecoveryCodes.Select(code => code.Replace("-", "", StringComparison.Ordinal)),
        ];
        Assert.All(secrets, secret => Assert.DoesNotContain(secret, dump, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task PhoneAndRecoveryCodes_AfterRestart_StillWork()
    {
        var (first, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = first;
        await using var restarted = new AppFactory(first.ConnectionString, keyRing: first.KeyRing);
        restarted.Clock.Advance(TimeSpan.FromMinutes(1));
        using var browser = restarted.CreateBrowser();

        await browser.LogInAsync("idil", PostgresFixture.Password);
        await browser.EnterCodeAsync(new Authenticator(owner.Phone.TypedKey, restarted.Clock).Code());
        Assert.True(await browser.IsLoggedInAsync());

        await browser.LogOutAsync();
        await browser.LogInAsync("idil", PostgresFixture.Password);
        await browser.EnterRecoveryCodeAsync(owner.RecoveryCodes[0]);
        Assert.True(await browser.IsLoggedInAsync());
    }

    /// <summary>Anahtarlık kaybolunca ikinci adım kendiliğinden kalkmaz; yolu sıfırlama komutudur.</summary>
    [Fact]
    public async Task Login_WhenTheKeyRingIsLost_ShowsTheErrorPageUntilTheSecondStepIsReset()
    {
        var (first, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = first;
        await using var app = new AppFactory(first.ConnectionString);
        app.Clock.Advance(TimeSpan.FromMinutes(1));
        using var browser = app.CreateBrowser();

        var password = await browser.LogInAsync("idil", PostgresFixture.Password);
        Assert.Equal("/giris/kod", password.Headers.Location?.OriginalString);
        var code = await browser.EnterCodeAsync(new Authenticator(owner.Phone.TypedKey, app.Clock).Code());
        Assert.Equal(HttpStatusCode.InternalServerError, code.StatusCode);
        Assert.Equal(
            "Bir sorun oluştu. Lütfen tekrar deneyin.",
            (await code.ReadPageAsync()).QuerySelector("[role=alert]")?.TextContent);
        Assert.False(await browser.IsLoggedInAsync());

        Assert.Equal(0, (await app.RunCommandAsync("user", "reset-two-factor", "--username", "idil")).ExitCode);
        using var again = app.CreateBrowser();
        await again.SetUpOwnerAsync(app.Clock);
    }

    /// <summary>Bütün tabloların bütün satırları, metin olarak.</summary>
    private static async Task<string> DumpAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        var tables = await ReadAsync(
            connection, "SELECT quote_ident(tablename) FROM pg_tables WHERE schemaname = 'public'");
        var dump = new StringBuilder();
        foreach (var table in tables)
        {
            dump.AppendJoin('\n', await ReadAsync(connection, string.Create(
                CultureInfo.InvariantCulture, $"SELECT row_to_json(t)::text FROM {table} t"))).Append('\n');
        }

        return dump.ToString();
    }

    private static async Task<List<string>> ReadAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<string>();
        while (await reader.ReadAsync())
        {
            rows.Add(reader.GetString(0));
        }

        return rows;
    }
}
