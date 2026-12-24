using System.Net;
using AngleSharp.Html.Dom;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PubLedger.Web.Shared.Data;
using Xunit;

namespace PubLedger.Web.Tests;

[Collection(PostgresGroup.Name)]
[Trait("Category", "Integration")]
public class TwoFactorLoginTests(PostgresFixture postgres)
{
    public const string FailureMessage =
        "Kod doğrulanamadı. Art arda 5 hatalı denemede hesap 15 dakika kilitlenir.";

    private const string CodePage = "/giris/kod";
    private const string RecoveryPage = "/giris/kurtarma-kodu";

    [Theory]
    [InlineData("idil")]
    [InlineData("İDİL")]
    public async Task Login_WithPasswordAndCode_ShowsOwnNameAndRole(string userName)
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        owner.Phone.WaitForNextCode();

        var password = await browser.LogInAsync(userName, PostgresFixture.Password);
        Assert.Equal(CodePage, password.Headers.Location?.OriginalString);
        var response = await browser.EnterCodeAsync(owner.Phone.Code());

        Assert.Equal("/", response.Headers.Location?.OriginalString);
        var home = await browser.GetPageAsync("/");
        Assert.Equal("İdil Sahip", home.QuerySelector("#display-name")?.TextContent);
        Assert.Equal("Sahip", home.QuerySelector("#role")?.TextContent);
        Assert.Equal("Çıkış", home.QuerySelector("form[action='/cikis'] button")?.TextContent);
        Assert.Null(home.QuerySelector("#recovery-notice"));
    }

    [Theory]
    [InlineData("/istenen?x=1", "/istenen?x=1")]
    [InlineData("https://kotu.example/", "/")]
    [InlineData("//kotu.example/", "/")]
    [InlineData("", "/")]
    public async Task Login_WithReturnAddress_GoesThereOnlyWhenLocal(string returnAddress, string expected)
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        owner.Phone.WaitForNextCode();

        await browser.LogInAsync("idil", PostgresFixture.Password, $"/giris?donus={Uri.EscapeDataString(returnAddress)}");
        var response = await browser.EnterCodeAsync(owner.Phone.Code());

        Assert.Equal(expected, response.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/guvenlik")]
    [InlineData("/cikis")]
    [InlineData("/olmayan-sayfa")]
    public async Task ProtectedPages_WithOnlyThePassword_ShowNothing(string address)
    {
        var (app, _) = await postgres.CreateAppWithOwnerAsync();
        await using var __ = app;
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("idil", PostgresFixture.Password);

        var response = await browser.GetAsync(new Uri(address, UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(
            $"https://localhost/giris?donus={Uri.EscapeDataString(address)}", response.Headers.Location?.OriginalString);
        Assert.Equal("", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(CodePage)]
    [InlineData(RecoveryPage)]
    [InlineData("/giris/kurulum")]
    [InlineData("/giris/kurulum/kodlar")]
    public async Task StepPages_WithoutAPassword_LeadToTheLoginPage(string address)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();

        var response = await browser.GetAsync(new Uri(address, UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal("/giris", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Code_JustBeforeTenMinutes_IsAccepted()
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("idil", PostgresFixture.Password);

        app.Clock.Advance(TimeSpan.FromMinutes(10) - TimeSpan.FromSeconds(1));
        await browser.EnterCodeAsync(owner.Phone.Code());

        Assert.True(await browser.IsLoggedInAsync());
    }

    [Fact]
    public async Task Code_AtTenMinutes_IsRejectedAndTheLoginPageSaysSo()
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("idil", PostgresFixture.Password);
        var token = await browser.GetTokenAsync(CodePage);

        app.Clock.Advance(TimeSpan.FromMinutes(10));
        var response = await browser.PostFormAsync(CodePage, token, ("Code", owner.Phone.Code()));

        Assert.Equal("/giris?sure=doldu", response.Headers.Location?.OriginalString);
        var login = await browser.GetPageAsync("/giris?sure=doldu");
        Assert.Equal(
            "Giriş süresi doldu. Lütfen yeniden giriş yapın.", login.QuerySelector("#expired")?.TextContent);
        Assert.False(await browser.IsLoggedInAsync());
    }

    /// <summary>Tarayıcı çerezi kendisi silseydi, sunucu süresi dolanı hiç başlamamış girişten ayıramazdı.</summary>
    [Fact]
    public async Task PendingLoginCookie_Always_HasSecurityAttributesAndNoVisibleExpiry()
    {
        var (app, _) = await postgres.CreateAppWithOwnerAsync();
        await using var __ = app;
        using var browser = app.CreateBrowser();

        var response = await browser.LogInAsync("idil", PostgresFixture.Password);

        var cookies = response.Headers.GetValues("Set-Cookie").ToList();
        var attributes = Assert.Single(cookies, c => c.StartsWith("publedger-giris=", StringComparison.Ordinal))
            .Split("; ").Skip(1).ToList();
        Assert.Contains("secure", attributes);
        Assert.Contains("httponly", attributes);
        Assert.Contains("samesite=lax", attributes);
        Assert.DoesNotContain(attributes, a => a.StartsWith("expires", StringComparison.Ordinal)
            || a.StartsWith("max-age", StringComparison.Ordinal));
        Assert.DoesNotContain(cookies, c => c.StartsWith("publedger=", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Cancel_Always_EndsThePendingLogin()
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("idil", PostgresFixture.Password);
        var token = await browser.GetTokenAsync(CodePage);

        var response = await browser.PostFormAsync($"{CodePage}?handler=Cancel", token);

        Assert.Equal("/giris", response.Headers.Location?.OriginalString);
        owner.Phone.WaitForNextCode();
        var late = await browser.PostFormAsync(CodePage, token, ("Code", owner.Phone.Code()));
        Assert.Equal("/giris", late.Headers.Location?.OriginalString);
        Assert.False(await browser.IsLoggedInAsync());
    }

    [Theory]
    [InlineData(-2, false)]
    [InlineData(-1, true)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public async Task Code_AroundTheCurrentOne_AcceptsOnlyTheNeighbours(int offset, bool accepted)
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        app.Clock.Advance(TimeSpan.FromMinutes(5));
        await browser.LogInAsync("idil", PostgresFixture.Password);

        await browser.EnterCodeAsync(owner.Phone.Code(offset));

        Assert.Equal(accepted, await browser.IsLoggedInAsync());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Code_AfterItWasUsed_IsRejectedTogetherWithOlderOnes(int offset)
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var first = app.CreateBrowser();
        app.Clock.Advance(TimeSpan.FromMinutes(5));
        await first.LogInAsOwnerAsync(owner);
        using var second = app.CreateBrowser();
        await second.LogInAsync("idil", PostgresFixture.Password);

        var response = await second.EnterCodeAsync(owner.Phone.Code(offset));

        await AssertRejectedAsync(response);
        Assert.False(await second.IsLoggedInAsync());
    }

    [Theory]
    [InlineData(CodePage)]
    [InlineData(RecoveryPage)]
    public async Task SameCode_WhenSentTwiceAtOnce_LogsInOnlyOnce(string page)
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        owner.Phone.WaitForNextCode();
        var code = page == CodePage ? owner.Phone.Code() : owner.RecoveryCodes[0];
        var browsers = Enumerable.Range(0, 4).Select(_ => app.CreateBrowser()).ToList();
        var tokens = new List<string>();
        foreach (var browser in browsers)
        {
            await browser.LogInAsync("idil", PostgresFixture.Password);
            tokens.Add(await browser.GetTokenAsync(page));
        }

        var responses = await Task.WhenAll(browsers.Zip(tokens, (browser, token) =>
            browser.PostFormAsync(page, token, ("Code", code))));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Redirect);
        browsers.ForEach(browser => browser.Dispose());
    }

    [Fact]
    public async Task RecoveryCodes_Always_WorkOnceEachAndShowTheRemainingCount()
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        for (var used = 1; used <= owner.RecoveryCodes.Length; used++)
        {
            await browser.LogInAsync("idil", PostgresFixture.Password);
            await browser.EnterRecoveryCodeAsync(owner.RecoveryCodes[used - 1]);

            // Damga doğrulaması oturum kimliğini yeniden kurar; mesaj buna rağmen görünmeli.
            app.Clock.Advance(TimeSpan.FromSeconds(1));
            var home = await browser.GetPageAsync("/");
            Assert.Equal(
                $"Kurtarma koduyla giriş yaptınız. Kalan kod: {10 - used}.",
                home.QuerySelector("#recovery-notice")?.TextContent);
            Assert.Null((await browser.GetPageAsync("/")).QuerySelector("#recovery-notice"));
            await browser.LogOutAsync();
        }

        await browser.LogInAsync("idil", PostgresFixture.Password);
        await AssertRejectedAsync(await browser.EnterRecoveryCodeAsync(owner.RecoveryCodes[0]));

        // Hiç kod kalmasa da telefon çalışır.
        await browser.LogInAsOwnerAsync(owner);
        Assert.True(await browser.IsLoggedInAsync());
    }

    [Theory]
    [InlineData("mert")]
    [InlineData("idil")]
    public async Task RecoveryNotice_WhenHomeWasNotOpened_IsNotShownInTheNextLogin(string nextUser)
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("idil", PostgresFixture.Password, "/giris?donus=%2Fguvenlik");
        await browser.EnterRecoveryCodeAsync(owner.RecoveryCodes[0]);
        app.Clock.Advance(TimeSpan.FromHours(13));

        if (nextUser == "idil")
        {
            await browser.LogInAsOwnerAsync(owner);
        }
        else
        {
            await browser.LogInAsync(nextUser, PostgresFixture.Password);
        }

        Assert.True(await browser.IsLoggedInAsync());
        Assert.Null((await browser.GetPageAsync("/")).QuerySelector("#recovery-notice"));
    }

    [Fact]
    public async Task RecoveryCode_WithSpellingDifferences_IsAccepted()
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("idil", PostgresFixture.Password);

        await browser.EnterRecoveryCodeAsync($" {owner.RecoveryCodes[0].Replace('-', ' ').ToLowerInvariant()} ");

        Assert.True(await browser.IsLoggedInAsync());
    }

    [Theory]
    [InlineData("password_hash = 'degisti', security_stamp = 'degisti'")]
    [InlineData("protected_totp_key = NULL, security_stamp = 'degisti'")]
    public async Task Code_WhenTheAccountWasResetMeanwhile_IsRejected(string change)
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        owner.Phone.WaitForNextCode();
        await browser.LogInAsync("idil", PostgresFixture.Password);
        await using (var scope = app.Services.CreateAsyncScope())
        {
#pragma warning disable EF1002 // değer testin kendi sabiti
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlRawAsync(
                $"UPDATE users SET {change} WHERE normalized_user_name = 'IDIL'", TestContext.Current.CancellationToken);
#pragma warning restore EF1002
        }

        var response = await browser.EnterCodeAsync(owner.Phone.Code());

        Assert.Equal("/giris?sure=doldu", response.Headers.Location?.OriginalString);
        Assert.False(await browser.IsLoggedInAsync());
    }

    [Theory]
    [InlineData(CodePage)]
    [InlineData(RecoveryPage)]
    public async Task StepRequests_WithoutAntiforgeryToken_AreRejected(string page)
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        owner.Phone.WaitForNextCode();
        await browser.LogInAsync("idil", PostgresFixture.Password);
        var code = page == CodePage ? owner.Phone.Code() : owner.RecoveryCodes[0];

        var response = await browser.PostFormAsync(page, token: "", ("Code", code));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(await browser.IsLoggedInAsync());
    }

    internal static async Task AssertRejectedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadPageAsync();
        Assert.Equal(FailureMessage, page.QuerySelector("#step-error")?.TextContent);
        Assert.Equal("", ((IHtmlInputElement)page.QuerySelector("#Code")!).Value);
    }
}
