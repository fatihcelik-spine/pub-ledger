using System.Net;
using Xunit;

namespace PubLedger.Web.Tests;

[Collection(PostgresGroup.Name)]
[Trait("Category", "Integration")]
public class TwoFactorSetupTests(PostgresFixture postgres)
{
    private const string Setup = "/giris/kurulum";
    private const string SetupCodes = "/giris/kurulum/kodlar";
    private const string ExpiredLogin = "/giris?sure=doldu";

    [Fact]
    public async Task Setup_WithValidCodeAndConfirmation_OpensTheRequestedPage()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();

        var password = await browser.LogInAsync("idil", PostgresFixture.Password, "/giris?donus=%2Fistenen%3Fx%3D1");
        Assert.Equal(Setup, password.Headers.Location?.OriginalString);
        var phone = await browser.ScanKeyAsync(app.Clock);
        var code = await browser.SubmitAsync(Setup, ("Code", phone.Code()));
        Assert.Equal(SetupCodes, code.Headers.Location?.OriginalString);
        Assert.False(await browser.IsLoggedInAsync());
        Assert.Equal(10, (await browser.ReadRecoveryCodesAsync()).Distinct().Count());
        var confirmation = await browser.SubmitAsync(SetupCodes);

        Assert.Equal("/istenen?x=1", confirmation.Headers.Location?.OriginalString);
        app.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.True(await browser.IsLoggedInAsync());
        // Kodlar bir daha gösterilmez.
        Assert.Empty(await browser.ReadRecoveryCodesAsync());
    }

    [Fact]
    public async Task Setup_WithWrongCode_ShowsTheMessageAndStaysOnTheSameKey()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("idil", PostgresFixture.Password);
        var phone = await browser.ScanKeyAsync(app.Clock);

        var response = await browser.SubmitAsync(Setup, ("Code", phone.WrongCode()));

        var page = await response.ReadPageAsync();
        Assert.Equal(TwoFactorLoginTests.FailureMessage, page.QuerySelector("#step-error")?.TextContent);
        Assert.Equal(phone.TypedKey, page.QuerySelector("#authenticator-key")?.TextContent);
        var codesPage = await browser.GetAsync(new Uri(SetupCodes, UriKind.Relative), TestContext.Current.CancellationToken);
        Assert.Equal(Setup, codesPage.Headers.Location?.OriginalString);
        Assert.False(await browser.IsLoggedInAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Setup_WhenLeftBeforeConfirmation_StartsOverWithANewKey(bool codeVerified)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var first = app.CreateBrowser();
        await first.LogInAsync("idil", PostgresFixture.Password);
        var oldPhone = await first.ScanKeyAsync(app.Clock);
        if (codeVerified)
        {
            await first.SubmitAsync(Setup, ("Code", oldPhone.Code()));
        }

        using var second = app.CreateBrowser();
        var password = await second.LogInAsync("idil", PostgresFixture.Password);

        Assert.Equal(Setup, password.Headers.Location?.OriginalString);
        var newPhone = await second.ScanKeyAsync(app.Clock);
        Assert.NotEqual(oldPhone.TypedKey, newPhone.TypedKey);
        var rejected = await second.SubmitAsync(Setup, ("Code", oldPhone.Code()));
        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
        var accepted = await second.SubmitAsync(Setup, ("Code", newPhone.Code()));
        Assert.Equal(SetupCodes, accepted.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Confirm_WithoutAVerifiedCode_ChangesNothing()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("idil", PostgresFixture.Password);

        var response = await browser.PostFormAsync(SetupCodes, await browser.GetTokenAsync(Setup));

        Assert.Equal(Setup, response.Headers.Location?.OriginalString);
        Assert.False(await browser.IsLoggedInAsync());
        Assert.Equal(Setup, (await browser.LogInAsync("idil", PostgresFixture.Password)).Headers.Location?.OriginalString);
    }

    /// <summary>Parolayı bilen biri, kod ekranı yerine kurulumu açıp kendi telefonunu tanıtamaz.</summary>
    [Theory]
    [InlineData(Setup)]
    [InlineData(SetupCodes)]
    public async Task SetupPages_WhenSecondStepIsAlreadySetUp_LeadBackToTheCodePage(string address)
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("idil", PostgresFixture.Password);
        var token = await browser.GetTokenAsync("/giris/kod");

        var get = await browser.GetAsync(new Uri(address, UriKind.Relative), TestContext.Current.CancellationToken);
        var post = await browser.PostFormAsync(address, token, ("Code", owner.Phone.Code()));

        Assert.Equal("/giris/kod", get.Headers.Location?.OriginalString);
        Assert.Equal("/giris/kod", post.Headers.Location?.OriginalString);
        Assert.False(await browser.IsLoggedInAsync());
        await browser.LogInAsOwnerAsync(owner);
        Assert.True(await browser.IsLoggedInAsync());
    }

    /// <summary>Kurulum tamamlanmadan başlamış ikinci bir kurulum, tamamlananın üzerine yazamaz.</summary>
    [Fact]
    public async Task Confirm_WhenTwoSetupsRace_OnlyOneSucceeds()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var first = app.CreateBrowser();
        using var second = app.CreateBrowser();
        var tokens = new List<string>();
        foreach (var browser in new[] { first, second })
        {
            await browser.LogInAsync("idil", PostgresFixture.Password);
            await browser.SubmitAsync(Setup, ("Code", (await browser.ScanKeyAsync(app.Clock)).Code()));
            tokens.Add(await browser.GetTokenAsync(SetupCodes));
        }

        var responses = await Task.WhenAll(
            first.PostFormAsync(SetupCodes, tokens[0]), second.PostFormAsync(SetupCodes, tokens[1]));

        Assert.Equal(["/", ExpiredLogin], responses.Select(r => r.Headers.Location?.OriginalString).Order());
    }

    [Theory]
    [InlineData(-1, "/")]
    [InlineData(0, ExpiredLogin)]
    public async Task Confirm_AroundTenMinutes_IsAcceptedOnlyBeforeTheLimit(int secondsFromLimit, string expected)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("idil", PostgresFixture.Password);
        app.Clock.Advance(TimeSpan.FromMinutes(5));
        await browser.SubmitAsync(Setup, ("Code", (await browser.ScanKeyAsync(app.Clock)).Code()));
        var token = await browser.GetTokenAsync(SetupCodes);

        // Süre paroladan başlar; kodun doğrulanması uzatmaz.
        app.Clock.Advance(TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(secondsFromLimit));
        var response = await browser.PostFormAsync(SetupCodes, token);

        Assert.Equal(expected, new Uri(new Uri("https://localhost"), response.Headers.Location!).PathAndQuery);
    }

    [Fact]
    public async Task Login_WithTheCodeUsedInSetup_IsRejected()
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("idil", PostgresFixture.Password);

        var response = await browser.EnterCodeAsync(owner.Phone.Code());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(await browser.IsLoggedInAsync());
    }

    [Fact]
    public async Task SetupRequests_WithoutAntiforgeryToken_AreRejected()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("idil", PostgresFixture.Password);
        var phone = await browser.ScanKeyAsync(app.Clock);

        var code = await browser.PostFormAsync(Setup, token: "", ("Code", phone.Code()));
        await browser.SubmitAsync(Setup, ("Code", phone.Code()));
        var confirmation = await browser.PostFormAsync(SetupCodes, token: "");

        Assert.Equal(HttpStatusCode.BadRequest, code.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, confirmation.StatusCode);
        Assert.False(await browser.IsLoggedInAsync());
    }
}
