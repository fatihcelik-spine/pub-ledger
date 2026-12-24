using System.Net;
using AngleSharp.Html.Dom;
using Xunit;

namespace PubLedger.Web.Tests;

[Collection(PostgresGroup.Name)]
[Trait("Category", "Integration")]
public class SecurityPageTests(PostgresFixture postgres)
{
    private const string Security = "/guvenlik";
    private const string VerifyPhone = "/guvenlik/onay?islem=telefon";
    private const string VerifyCodes = "/guvenlik/onay?islem=kodlar";
    private const string NewPhone = "/guvenlik/telefon";
    private const string NewCodes = "/guvenlik/kodlar";
    private const string FailureMessage =
        "Bilgiler doğrulanamadı. Art arda 5 hatalı denemede hesap 15 dakika kilitlenir.";

    [Fact]
    public async Task Security_ForTheOwner_IsLinkedAndShowsTheState()
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        await browser.LogInAsOwnerAsync(owner);

        Assert.NotNull((await browser.GetPageAsync("/")).QuerySelector("a[href='/guvenlik']"));
        var page = await browser.GetPageAsync(Security);
        Assert.Equal("İki adımlı doğrulama açık", page.QuerySelector("#two-factor-state")?.TextContent);
        Assert.Equal("Kalan kurtarma kodu: 10", page.QuerySelector("#remaining-codes")?.TextContent);
        Assert.Equal(
            ["Yeni telefon tanıt", "Kurtarma kodlarını yenile"],
            page.QuerySelectorAll("a.button").Select(link => link.TextContent));
        Assert.Null(page.QuerySelector("#security-message"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NewPhone_AfterConfirmation_ReplacesThePhoneAndCodesAndEndsOtherSessions(bool verifyWithRecoveryCode)
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var other = app.CreateBrowser();
        await other.LogInAsOwnerAsync(owner);
        using var browser = app.CreateBrowser();
        await browser.LogInAsOwnerAsync(owner);
        owner.Phone.WaitForNextCode();

        var verified = await VerifyAsync(
            browser, VerifyPhone, verifyWithRecoveryCode ? owner.RecoveryCodes[0] : owner.Phone.Code());
        Assert.Equal(NewPhone, verified.Headers.Location?.OriginalString);
        var phone = await browser.ScanKeyAsync(app.Clock, NewPhone);
        await browser.SubmitAsync(NewPhone, ("Code", phone.Code()));
        var codes = await browser.ReadRecoveryCodesAsync(NewCodes);
        var confirmed = await browser.SubmitAsync(NewCodes);

        Assert.Equal(Security, confirmed.Headers.Location?.OriginalString);
        app.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(
            "Yeni telefon tanıtıldı.",
            (await browser.GetPageAsync(Security)).QuerySelector("#security-message")?.TextContent);
        Assert.False(await other.IsLoggedInAsync());

        using var next = app.CreateBrowser();
        await next.LogInAsync("idil", PostgresFixture.Password);
        await TwoFactorLoginTests.AssertRejectedAsync(await next.EnterCodeAsync(owner.Phone.Code()));
        await TwoFactorLoginTests.AssertRejectedAsync(await next.EnterRecoveryCodeAsync(owner.RecoveryCodes[1]));
        await next.EnterCodeAsync(phone.Code());
        Assert.True(await next.IsLoggedInAsync());
        await next.LogOutAsync();
        await next.LogInAsync("idil", PostgresFixture.Password);
        await next.EnterRecoveryCodeAsync(codes[0]);
        Assert.True(await next.IsLoggedInAsync());
    }

    [Fact]
    public async Task NewCodes_AfterConfirmation_ReplaceOnlyTheCodesAndEndOtherSessions()
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var other = app.CreateBrowser();
        await other.LogInAsOwnerAsync(owner);
        using var browser = app.CreateBrowser();
        await browser.LogInAsOwnerAsync(owner);
        owner.Phone.WaitForNextCode();

        await VerifyAsync(browser, VerifyCodes, owner.Phone.Code());
        var codes = await browser.ReadRecoveryCodesAsync(NewCodes);
        await browser.SubmitAsync(NewCodes);

        app.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(
            "Kurtarma kodları yenilendi.",
            (await browser.GetPageAsync(Security)).QuerySelector("#security-message")?.TextContent);
        Assert.False(await other.IsLoggedInAsync());
        // Kodlar bir daha gösterilmez.
        Assert.Empty(await browser.ReadRecoveryCodesAsync(NewCodes));

        await other.LogInAsync("idil", PostgresFixture.Password);
        await TwoFactorLoginTests.AssertRejectedAsync(await other.EnterRecoveryCodeAsync(owner.RecoveryCodes[0]));
        await other.EnterRecoveryCodeAsync(codes[0]);
        Assert.True(await other.IsLoggedInAsync());
        await other.LogOutAsync();
        await other.LogInAsOwnerAsync(owner);
        Assert.True(await other.IsLoggedInAsync());
    }

    [Theory]
    [InlineData(VerifyPhone)]
    [InlineData(VerifyCodes)]
    public async Task Change_WhenLeftBeforeConfirmation_KeepsThePhoneAndCodes(string verify)
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        await browser.LogInAsOwnerAsync(owner);
        owner.Phone.WaitForNextCode();
        await VerifyAsync(browser, verify, owner.Phone.Code());
        if (verify == VerifyPhone)
        {
            await browser.SubmitAsync(NewPhone, ("Code", (await browser.ScanKeyAsync(app.Clock, NewPhone)).Code()));
        }

        Assert.Equal(10, (await browser.ReadRecoveryCodesAsync(NewCodes)).Length);

        using var next = app.CreateBrowser();
        await next.LogInAsOwnerAsync(owner);
        Assert.True(await next.IsLoggedInAsync());
        await next.LogOutAsync();
        await next.LogInAsync("idil", PostgresFixture.Password);
        await next.EnterRecoveryCodeAsync(owner.RecoveryCodes[0]);
        Assert.True(await next.IsLoggedInAsync());
    }

    [Theory]
    [InlineData(PostgresFixture.Password, false)]
    [InlineData("yanlis bir parola", true)]
    [InlineData("yanlis bir parola", false)]
    public async Task Change_WithoutBothPasswordAndCode_DoesNotStart(string password, bool correctCode)
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        await browser.LogInAsOwnerAsync(owner);
        owner.Phone.WaitForNextCode();

        var response = await VerifyAsync(
            browser, VerifyPhone, correctCode ? owner.Phone.Code() : owner.Phone.WrongCode(), password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadPageAsync();
        Assert.Equal(FailureMessage, page.QuerySelector("#step-error")?.TextContent);
        Assert.Equal("", ((IHtmlInputElement)page.QuerySelector("#Password")!).Value);
        Assert.Equal("", ((IHtmlInputElement)page.QuerySelector("#Code")!).Value);
        foreach (var address in new[] { NewPhone, NewCodes })
        {
            var get = await browser.GetAsync(new Uri(address, UriKind.Relative), TestContext.Current.CancellationToken);
            Assert.Equal(Security, get.Headers.Location?.OriginalString);
        }

        // Parola hatalıysa doğru kod harcanmaz.
        var retry = await VerifyAsync(browser, VerifyPhone, owner.Phone.Code());
        Assert.Equal(NewPhone, retry.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task NewPhone_WithoutAVerifiedCode_CannotBeConfirmed()
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        await browser.LogInAsOwnerAsync(owner);
        owner.Phone.WaitForNextCode();
        await VerifyAsync(browser, VerifyPhone, owner.Phone.Code());

        var response = await browser.PostFormAsync(NewCodes, await browser.GetTokenAsync(NewPhone));

        Assert.Equal(NewPhone, response.Headers.Location?.OriginalString);
        using var next = app.CreateBrowser();
        await next.LogInAsOwnerAsync(owner);
        Assert.True(await next.IsLoggedInAsync());
    }

    /// <summary>Sahip değişikliği oldu sanıp eski telefonunu ve kodlarını atmamalı.</summary>
    [Theory]
    [InlineData(NewCodes, "kilit")]
    [InlineData(NewCodes, "süre")]
    [InlineData(NewPhone, "süre")]
    public async Task Change_WhenItCannotBeCompleted_SaysSoAndKeepsTheOldPhone(string page, string reason)
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        await browser.LogInAsOwnerAsync(owner);
        owner.Phone.WaitForNextCode();
        await VerifyAsync(browser, VerifyPhone, owner.Phone.Code());
        var phone = await browser.ScanKeyAsync(app.Clock, NewPhone);
        if (page == NewCodes)
        {
            await browser.SubmitAsync(NewPhone, ("Code", phone.Code()));
        }

        var token = await browser.GetTokenAsync(page);
        using var other = app.CreateBrowser();
        if (reason == "süre")
        {
            app.Clock.Advance(TimeSpan.FromMinutes(10));
        }
        else
        {
            for (var attempt = 0; attempt < 5; attempt++)
            {
                await other.LogInAsync("idil", "yanlis bir parola");
            }
        }

        var response = await browser.PostFormAsync(page, token, ("Code", phone.Code()));

        Assert.Equal(Security, response.Headers.Location?.OriginalString);
        var security = await browser.GetPageAsync(Security);
        Assert.Equal(
            "Değişiklik tamamlanmadı. Eski telefonunuz ve kurtarma kodlarınız geçerli.",
            security.QuerySelector("#change-failed")?.TextContent);
        Assert.Null(security.QuerySelector("#security-message"));
        Assert.Null((await browser.GetPageAsync(Security)).QuerySelector("#change-failed"));

        app.Clock.Advance(TimeSpan.FromMinutes(15));
        await other.LogInAsOwnerAsync(owner);
        Assert.True(await other.IsLoggedInAsync());
    }

    [Fact]
    public async Task ChangePages_WithoutAStartedChange_ShowNoWarning()
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        await browser.LogInAsOwnerAsync(owner);

        await browser.GetPageAsync(NewCodes);
        await browser.GetPageAsync(NewPhone);

        Assert.Null((await browser.GetPageAsync(Security)).QuerySelector("#change-failed"));
    }

    [Fact]
    public async Task Login_WithTheCodeUsedForTheNewPhone_IsRejected()
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        await browser.LogInAsOwnerAsync(owner);
        owner.Phone.WaitForNextCode();
        await VerifyAsync(browser, VerifyPhone, owner.Phone.Code());
        var phone = await browser.ScanKeyAsync(app.Clock, NewPhone);
        await browser.SubmitAsync(NewPhone, ("Code", phone.Code()));
        await browser.SubmitAsync(NewCodes);

        using var next = app.CreateBrowser();
        await next.LogInAsync("idil", PostgresFixture.Password);

        await TwoFactorLoginTests.AssertRejectedAsync(await next.EnterCodeAsync(phone.Code()));
    }

    /// <summary>Saat ilerler ki oturum doğrulaması hesabı önce izlemeye alsın: kilit altında yine taze okunmalı.</summary>
    [Fact]
    public async Task WrongAttempts_WhenSentAtOnce_LockTheAccountForLoginToo()
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        await browser.LogInAsOwnerAsync(owner);
        app.Clock.Advance(TimeSpan.FromMinutes(1));
        var token = await browser.GetTokenAsync(VerifyPhone);
        app.Clock.Advance(TimeSpan.FromSeconds(1));

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => browser.PostFormAsync(
            VerifyPhone, token, ("Password", PostgresFixture.Password), ("Code", owner.Phone.WrongCode()))));

        var locked = await VerifyAsync(browser, VerifyPhone, owner.Phone.Code());
        Assert.Equal(FailureMessage, (await locked.ReadPageAsync()).QuerySelector("#step-error")?.TextContent);
        using var next = app.CreateBrowser();
        Assert.Equal(HttpStatusCode.OK, (await next.LogInAsync("idil", PostgresFixture.Password)).StatusCode);
        Assert.True(await browser.IsLoggedInAsync());
    }

    [Fact]
    public async Task SameRecoveryCode_WhenSentTwiceAtOnce_StartsOnlyOneChange()
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        await browser.LogInAsOwnerAsync(owner);
        app.Clock.Advance(TimeSpan.FromMinutes(1));
        var token = await browser.GetTokenAsync(VerifyCodes);
        app.Clock.Advance(TimeSpan.FromSeconds(1));

        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => browser.PostFormAsync(
            VerifyCodes, token, ("Password", PostgresFixture.Password), ("Code", owner.RecoveryCodes[0]))));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Redirect);
    }

    [Theory]
    [InlineData(Security)]
    [InlineData(VerifyPhone)]
    [InlineData(VerifyCodes)]
    [InlineData(NewPhone)]
    [InlineData(NewCodes)]
    public async Task SecurityPages_ForTheManager_ShowNoAccess(string address)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("mert", PostgresFixture.Password);
        var home = await browser.GetPageAsync("/");
        Assert.Null(home.QuerySelector("a[href='/guvenlik']"));
        var token = await browser.GetTokenAsync("/");

        var get = await browser.GetAsync(new Uri(address, UriKind.Relative), TestContext.Current.CancellationToken);
        var post = await browser.PostFormAsync(
            address, token, ("Password", PostgresFixture.Password), ("Code", "123456"));

        foreach (var response in new[] { get, post })
        {
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.StartsWith("/erisim-yok", response.Headers.Location!.PathAndQuery, StringComparison.Ordinal);
            var denied = await browser.GetAsync(response.Headers.Location, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
            Assert.Equal(
                "Bu sayfaya erişiminiz yok.",
                (await denied.ReadPageAsync()).QuerySelector("[role=alert]")?.TextContent);
        }
    }

    [Fact]
    public async Task SecurityRequests_WithoutAntiforgeryToken_AreRejected()
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        await browser.LogInAsOwnerAsync(owner);
        owner.Phone.WaitForNextCode();

        var verify = await browser.PostFormAsync(
            VerifyPhone, token: "", ("Password", PostgresFixture.Password), ("Code", owner.Phone.Code()));
        await VerifyAsync(browser, VerifyPhone, owner.Phone.Code());
        var phone = await browser.ScanKeyAsync(app.Clock, NewPhone);
        var newPhone = await browser.PostFormAsync(NewPhone, token: "", ("Code", phone.Code()));
        await browser.SubmitAsync(NewPhone, ("Code", phone.Code()));
        var newCodes = await browser.PostFormAsync(NewCodes, token: "");

        Assert.All([verify, newPhone, newCodes], r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
        using var next = app.CreateBrowser();
        await next.LogInAsOwnerAsync(owner);
        Assert.True(await next.IsLoggedInAsync());
    }

    private static Task<HttpResponseMessage> VerifyAsync(
        HttpClient browser, string address, string code, string password = PostgresFixture.Password) =>
        browser.SubmitAsync(address, ("Password", password), ("Code", code));
}
