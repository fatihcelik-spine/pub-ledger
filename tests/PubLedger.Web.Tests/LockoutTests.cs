using Xunit;

namespace PubLedger.Web.Tests;

[Collection(PostgresGroup.Name)]
[Trait("Category", "Integration")]
public class LockoutTests(PostgresFixture postgres)
{
    private const string WrongPassword = "yanlis bir parola";

    [Fact]
    public async Task Login_AfterFiveFailures_IsRejectedUntilFifteenMinutesPass()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();
        await FailAsync(browser, times: 5);

        app.Clock.Advance(TimeSpan.FromMinutes(15) - TimeSpan.FromSeconds(1));
        await browser.LogInAsync("idil", PostgresFixture.Password);
        Assert.False(await browser.IsLoggedInAsync());

        app.Clock.Advance(TimeSpan.FromSeconds(1));
        await browser.LogInAsync("idil", PostgresFixture.Password);
        Assert.True(await browser.IsLoggedInAsync());
    }

    [Fact]
    public async Task Login_AfterFourFailures_SucceedsAndResetsTheCounter()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();

        for (var round = 0; round < 2; round++)
        {
            await FailAsync(browser, times: 4);
            await browser.LogInAsync("idil", PostgresFixture.Password);
            Assert.True(await browser.IsLoggedInAsync());
            await browser.LogOutAsync();
        }
    }

    [Fact]
    public async Task Login_WhenOneAccountIsLocked_OtherAccountsStillWork()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();
        await FailAsync(browser, times: 5);

        await browser.LogInAsync("mert", PostgresFixture.Password);

        Assert.True(await browser.IsLoggedInAsync());
    }

    [Fact]
    public async Task Login_WithSimultaneousFailures_CountsEveryAttempt()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();
        var token = await browser.GetTokenAsync("/giris");

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ =>
            browser.PostFormAsync("/giris", token, ("UserName", "idil"), ("Password", WrongPassword))));

        await browser.LogInAsync("idil", PostgresFixture.Password);
        Assert.False(await browser.IsLoggedInAsync());
    }

    private static async Task FailAsync(HttpClient browser, int times)
    {
        for (var attempt = 0; attempt < times; attempt++)
        {
            await browser.LogInAsync("idil", WrongPassword);
        }
    }
}
