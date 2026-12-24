using System.Net;
using Xunit;

namespace PubLedger.Web.Tests;

[Collection(PostgresGroup.Name)]
[Trait("Category", "Integration")]
public class ErrorPageTests(PostgresFixture postgres)
{
    private const string Unreachable = "Host=127.0.0.1;Port=1;Database=gizli_db;Username=gizli_kullanici;Password=gizli_parola;Timeout=2";

    private static readonly string[] _leaks =
        ["gizli_", "127.0.0.1", "Npgsql", "Exception", "SELECT", "PubLedger.", "test_", "   at "];

    [Fact]
    public async Task Login_WhenDatabaseIsUnreachable_ShowsTheGenericErrorOnly()
    {
        await using var app = new AppFactory(Unreachable);
        using var browser = app.CreateBrowser();

        var response = await browser.LogInAsync("idil", PostgresFixture.Password);

        await AssertGenericErrorAsync(response);
    }

    /// <param name="minutesLater">0'dan büyükse oturum doğrulaması da veritabanına gider ve hata oradan gelir.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(31)]
    public async Task Home_WhenDatabaseIsLostDuringSession_ShowsTheGenericErrorOnly(int minutesLater)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("mert", PostgresFixture.Password);
        await postgres.DropDatabaseAsync(app.ConnectionString);
        app.Clock.Advance(TimeSpan.FromMinutes(minutesLater));

        var response = await browser.GetAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

        await AssertGenericErrorAsync(response);
    }

    [Fact]
    public async Task Stylesheet_WhenDatabaseIsLostDuringSession_IsStillServed()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("mert", PostgresFixture.Password);
        await postgres.DropDatabaseAsync(app.ConnectionString);
        app.Clock.Advance(TimeSpan.FromMinutes(1));

        var response = await browser.GetAsync(new Uri("/css/site.css", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task AssertGenericErrorAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var page = await response.ReadPageAsync();
        Assert.Equal("Bir sorun oluştu. Lütfen tekrar deneyin.", page.QuerySelector("[role=alert]")?.TextContent);
        Assert.All(_leaks, leak => Assert.DoesNotContain(leak, html, StringComparison.Ordinal));
    }
}
