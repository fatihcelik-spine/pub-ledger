using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PubLedger.Web.Shared.Cli;
using PubLedger.Web.Shared.Data;
using Xunit;

namespace PubLedger.Web.Tests;

[Collection(PostgresGroup.Name)]
[Trait("Category", "Integration")]
public class ResetCommandTests(PostgresFixture postgres)
{
    private const string NewPassword = "yepyeni bir parola";
    private const string WrongPassword = "yanlis bir parola";

    [Fact]
    public async Task ResetPassword_ForTheManager_ReplacesItUnlocksAndEndsSessions()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var open = app.CreateBrowser();
        await open.LogInAsync("mert", PostgresFixture.Password);
        using var browser = app.CreateBrowser();
        await LockAsync(browser, "mert");

        var result = await ResetPasswordAsync(app, "MERT", NewPassword, NewPassword);

        Assert.Equal(CliCommands.Success, result.ExitCode);
        Assert.DoesNotContain(NewPassword, result.Output + result.Error, StringComparison.Ordinal);
        app.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.False(await open.IsLoggedInAsync());
        await browser.LogInAsync("mert", PostgresFixture.Password);
        Assert.False(await browser.IsLoggedInAsync());
        await browser.LogInAsync("mert", NewPassword);
        Assert.True(await browser.IsLoggedInAsync());
    }

    [Fact]
    public async Task ResetPassword_ForTheOwner_KeepsThePhoneAndRecoveryCodes()
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var open = app.CreateBrowser();
        await open.LogInAsOwnerAsync(owner);
        owner.Phone.WaitForNextCode();
        using var pending = app.CreateBrowser();
        await pending.LogInAsync("idil", PostgresFixture.Password);
        using var browser = app.CreateBrowser();
        await LockAsync(browser, "idil");

        Assert.Equal(CliCommands.Success, (await ResetPasswordAsync(app, "idil", NewPassword, NewPassword)).ExitCode);

        app.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.False(await open.IsLoggedInAsync());
        // Eski parolayla başlamış giriş doğru kodla da tamamlanamaz.
        var late = await pending.EnterCodeAsync(owner.Phone.Code());
        Assert.Equal("/giris?sure=doldu", late.Headers.Location?.OriginalString);
        Assert.False(await pending.IsLoggedInAsync());

        Assert.Equal(HttpStatusCode.OK, (await browser.LogInAsync("idil", PostgresFixture.Password)).StatusCode);
        var password = await browser.LogInAsync("idil", NewPassword);
        Assert.Equal("/giris/kod", password.Headers.Location?.OriginalString);
        await browser.EnterCodeAsync(owner.Phone.Code());
        Assert.True(await browser.IsLoggedInAsync());
        await browser.LogOutAsync();
        await browser.LogInAsync("idil", NewPassword);
        await browser.EnterRecoveryCodeAsync(owner.RecoveryCodes[0]);
        Assert.True(await browser.IsLoggedInAsync());
    }

    [Theory]
    [InlineData("kimse", NewPassword, NewPassword, "bu kullanıcı adı yok")]
    [InlineData("mert", "onbirkarakt", "onbirkarakt", "12–128 karakter")]
    [InlineData("mert", "             ", "             ", "12–128 karakter")]
    [InlineData("mert", NewPassword, "baska bir parola", "iki parola aynı değil")]
    public async Task ResetPassword_WithInvalidInput_FailsAndChangesNothing(
        string userName, string password, string repeated, string expected)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var open = app.CreateBrowser();
        await open.LogInAsync("mert", PostgresFixture.Password);
        var before = await ReadAccountsAsync(app);

        var result = await ResetPasswordAsync(app, userName, password, repeated);

        await AssertFailedAsync(app, result, expected, before);
        app.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(await open.IsLoggedInAsync());
    }

    [Theory]
    [InlineData(12, true)]
    [InlineData(128, true)]
    [InlineData(129, false)]
    public async Task ResetPassword_AtTheLengthLimits_FollowsTheAccountRule(int length, bool accepted)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        var password = new string('a', length);

        var result = await ResetPasswordAsync(app, "mert", password, password);

        Assert.Equal(accepted ? CliCommands.Success : CliCommands.Failure, result.ExitCode);
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("mert", accepted ? password : PostgresFixture.Password);
        Assert.True(await browser.IsLoggedInAsync());
    }

    [Fact]
    public async Task ResetTwoFactor_ForTheOwner_AsksForANewSetup()
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var open = app.CreateBrowser();
        await open.LogInAsOwnerAsync(owner);
        owner.Phone.WaitForNextCode();
        using var pending = app.CreateBrowser();
        await pending.LogInAsync("idil", PostgresFixture.Password);
        var token = await pending.GetTokenAsync("/giris/kod");

        var result = await ResetTwoFactorAsync(app, "İdil");

        Assert.Equal(CliCommands.Success, result.ExitCode);
        app.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.False(await open.IsLoggedInAsync());
        var late = await pending.PostFormAsync("/giris/kod", token, ("Code", owner.Phone.Code()));
        Assert.Equal("/giris?sure=doldu", late.Headers.Location?.OriginalString);
        var lateRecovery = await pending.PostFormAsync(
            "/giris/kurtarma-kodu", token, ("Code", owner.RecoveryCodes[0]));
        Assert.Equal("/giris?sure=doldu", lateRecovery.Headers.Location?.OriginalString);

        using var browser = app.CreateBrowser();
        var password = await browser.LogInAsync("idil", PostgresFixture.Password);
        Assert.Equal("/giris/kurulum", password.Headers.Location?.OriginalString);
        await TwoFactorLoginTests.AssertRejectedAsync(
            await browser.SubmitAsync("/giris/kurulum", ("Code", owner.Phone.Code())));

        using var again = app.CreateBrowser();
        var replaced = await again.SetUpOwnerAsync(app.Clock);
        using var next = app.CreateBrowser();
        await next.LogInAsync("idil", PostgresFixture.Password);
        await TwoFactorLoginTests.AssertRejectedAsync(await next.EnterRecoveryCodeAsync(owner.RecoveryCodes[0]));
        await next.EnterRecoveryCodeAsync(replaced.RecoveryCodes[0]);
        Assert.True(await next.IsLoggedInAsync());
    }

    [Fact]
    public async Task ResetTwoFactor_WhenLocked_KeepsTheLock()
    {
        var (app, _) = await postgres.CreateAppWithOwnerAsync();
        await using var __ = app;
        using var browser = app.CreateBrowser();
        await LockAsync(browser, "idil");

        Assert.Equal(CliCommands.Success, (await ResetTwoFactorAsync(app, "idil")).ExitCode);

        Assert.Equal(HttpStatusCode.OK, (await browser.LogInAsync("idil", PostgresFixture.Password)).StatusCode);
        app.Clock.Advance(TimeSpan.FromMinutes(15));
        var password = await browser.LogInAsync("idil", PostgresFixture.Password);
        Assert.Equal("/giris/kurulum", password.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData("kimse", "bu kullanıcı adı yok")]
    [InlineData("mert", "yalnız Sahip hesabında")]
    [InlineData("idil", "kurulu değil")]
    public async Task ResetTwoFactor_WithInvalidAccount_FailsAndChangesNothing(string userName, string expected)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        var before = await ReadAccountsAsync(app);

        await AssertFailedAsync(app, await ResetTwoFactorAsync(app, userName), expected, before);
    }

    private static Task<CommandResult> ResetPasswordAsync(
        AppFactory app, string userName, string password, string repeated) =>
        app.RunCommandAsync([password, repeated], ["user", "reset-password", "--username", userName]);

    private static Task<CommandResult> ResetTwoFactorAsync(AppFactory app, string userName) =>
        app.RunCommandAsync("user", "reset-two-factor", "--username", userName);

    private static async Task LockAsync(HttpClient browser, string userName)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await browser.LogInAsync(userName, WrongPassword);
        }
    }

    private static async Task AssertFailedAsync(
        AppFactory app, CommandResult result, string expected, List<string> before)
    {
        Assert.Equal(CliCommands.Failure, result.ExitCode);
        Assert.Contains(expected, result.Error, StringComparison.Ordinal);
        Assert.Equal("", result.Output);
        Assert.Equal(before, await ReadAccountsAsync(app));
    }

    private static async Task<List<string>> ReadAccountsAsync(AppFactory app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database
            .SqlQuery<string>($"SELECT u::text AS \"Value\" FROM users u ORDER BY id")
            .ToListAsync(TestContext.Current.CancellationToken);
    }
}
