using System.Net;
using Xunit;

namespace PubLedger.Web.Tests;

[Collection(PostgresGroup.Name)]
[Trait("Category", "Integration")]
public class TwoFactorLockoutTests(PostgresFixture postgres)
{
    private const string WrongPassword = "yanlis bir parola";
    private const string WrongRecoveryCode = "AAAA-AAAA-AAAA-AAAA";

    /// <param name="attempts">P: hatalı parola, K: hatalı doğrulama kodu, R: hatalı kurtarma kodu.</param>
    [Theory]
    [InlineData("KKKKK")]
    [InlineData("RRRRR")]
    [InlineData("PKRPK")]
    [InlineData("KPRKP")]
    public async Task Login_AfterFiveMixedFailures_IsLockedForFifteenMinutes(string attempts)
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        // Yarım giriş kilitten önce başlar: kilit kod ekranında da geçmeli.
        app.Clock.Advance(TimeSpan.FromMinutes(1));
        await browser.LogInAsync("idil", PostgresFixture.Password);
        foreach (var attempt in attempts)
        {
            await FailAsync(browser, owner, attempt);
        }

        await TwoFactorLoginTests.AssertRejectedAsync(await browser.EnterCodeAsync(owner.Phone.Code()));
        await TwoFactorLoginTests.AssertRejectedAsync(await browser.EnterRecoveryCodeAsync(owner.RecoveryCodes[0]));

        app.Clock.Advance(TimeSpan.FromMinutes(15) - TimeSpan.FromSeconds(1));
        Assert.Equal(HttpStatusCode.OK, (await browser.LogInAsync("idil", PostgresFixture.Password)).StatusCode);

        app.Clock.Advance(TimeSpan.FromSeconds(1));
        var password = await browser.LogInAsync("idil", PostgresFixture.Password);
        Assert.Equal("/giris/kod", password.Headers.Location?.OriginalString);
        await browser.EnterCodeAsync(owner.Phone.Code());
        Assert.True(await browser.IsLoggedInAsync());
    }

    [Fact]
    public async Task CorrectPassword_BetweenWrongCodes_DoesNotResetTheCounter()
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        app.Clock.Advance(TimeSpan.FromMinutes(1));
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var password = await browser.LogInAsync("idil", PostgresFixture.Password);
            Assert.Equal("/giris/kod", password.Headers.Location?.OriginalString);
            await browser.EnterCodeAsync(owner.Phone.WrongCode());
        }

        await TwoFactorLoginTests.AssertRejectedAsync(await browser.EnterCodeAsync(owner.Phone.Code()));
        Assert.Equal(HttpStatusCode.OK, (await browser.LogInAsync("idil", PostgresFixture.Password)).StatusCode);
    }

    [Fact]
    public async Task CompletedLogin_AfterFourFailures_ResetsTheCounter()
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        for (var round = 0; round < 2; round++)
        {
            await browser.LogInAsync("idil", PostgresFixture.Password);
            foreach (var attempt in "PKRK")
            {
                await FailAsync(browser, owner, attempt);
            }

            await browser.LogInAsOwnerAsync(owner);
            Assert.True(await browser.IsLoggedInAsync());
            await browser.LogOutAsync();
        }
    }

    [Fact]
    public async Task WrongCodes_WhenSentAtOnce_AreAllCounted()
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        app.Clock.Advance(TimeSpan.FromMinutes(1));
        await browser.LogInAsync("idil", PostgresFixture.Password);
        var token = await browser.GetTokenAsync("/giris/kod");

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ =>
            browser.PostFormAsync("/giris/kod", token, ("Code", owner.Phone.WrongCode()))));

        await TwoFactorLoginTests.AssertRejectedAsync(await browser.EnterCodeAsync(owner.Phone.Code()));
    }

    [Fact]
    public async Task WrongCodes_DuringSetup_LockTheAccountToo()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("idil", PostgresFixture.Password);
        var phone = await browser.ScanKeyAsync(app.Clock);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await browser.SubmitAsync("/giris/kurulum", ("Code", phone.WrongCode()));
        }

        await TwoFactorLoginTests.AssertRejectedAsync(
            await browser.SubmitAsync("/giris/kurulum", ("Code", phone.Code())));
        Assert.Equal(HttpStatusCode.OK, (await browser.LogInAsync("idil", PostgresFixture.Password)).StatusCode);
    }

    private static Task<HttpResponseMessage> FailAsync(HttpClient browser, Owner owner, char attempt) => attempt switch
    {
        'P' => browser.LogInAsync("idil", WrongPassword),
        'K' => browser.EnterCodeAsync(owner.Phone.WrongCode()),
        _ => browser.EnterRecoveryCodeAsync(WrongRecoveryCode),
    };
}
