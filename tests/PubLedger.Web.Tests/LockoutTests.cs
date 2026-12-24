using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using PubLedger.Web.Shared.Data;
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
        await browser.LogInAsync("mert", PostgresFixture.Password);
        Assert.False(await browser.IsLoggedInAsync());

        app.Clock.Advance(TimeSpan.FromSeconds(1));
        await browser.LogInAsync("mert", PostgresFixture.Password);
        Assert.True(await browser.IsLoggedInAsync());
    }

    [Fact]
    public async Task Login_AfterLockoutExpires_AllowsFiveNewAttempts()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();
        await FailAsync(browser, times: 5);
        app.Clock.Advance(TimeSpan.FromMinutes(15));

        await FailAsync(browser, times: 4);
        await browser.LogInAsync("mert", PostgresFixture.Password);

        Assert.True(await browser.IsLoggedInAsync());
    }

    [Theory]
    [InlineData("mert")]
    [InlineData("kimse")]
    public async Task Login_WhetherOrNotAccountExists_VerifiesOnePasswordHash(string userName)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        var hasher = new InterceptingHasher(() => { });
        await using var intercepted = new AppFactory(
            app.ConnectionString, services => services.AddSingleton<IPasswordHasher<AppUser>>(hasher));
        using var browser = intercepted.CreateBrowser();

        await browser.LogInAsync(userName, WrongPassword);

        Assert.Equal(1, hasher.Calls);
    }

    [Fact]
    public async Task Login_AfterFourFailures_SucceedsAndResetsTheCounter()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();

        for (var round = 0; round < 2; round++)
        {
            await FailAsync(browser, times: 4);
            await browser.LogInAsync("mert", PostgresFixture.Password);
            Assert.True(await browser.IsLoggedInAsync());
            await browser.LogOutAsync();
        }
    }

    [Fact]
    public async Task Login_WhenOneAccountIsLocked_OtherAccountsStillWork()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();
        await FailAsync(browser, times: 5, userName: "idil");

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
            browser.PostFormAsync("/giris", token, ("UserName", "mert"), ("Password", WrongPassword))));

        await browser.LogInAsync("mert", PostgresFixture.Password);
        Assert.False(await browser.IsLoggedInAsync());
    }

    private static async Task FailAsync(HttpClient browser, int times, string userName = "mert")
    {
        for (var attempt = 0; attempt < times; attempt++)
        {
            await browser.LogInAsync(userName, WrongPassword);
        }
    }

    /// <summary>
    /// Parola doğrulanırken hesap satırı kilitli değildir (paralel istekler sıraya girip hesabı ele vermez);
    /// o sırada kilitlenen veya parolası değişen hesaba, az önce doğru olan parolayla da girilmez.
    /// </summary>
    [Theory]
    [InlineData("lockout_end = @until")]
    [InlineData("password_hash = 'degisti'")]
    public async Task Login_WhenAccountChangesDuringPasswordCheck_IsRejected(string change)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        var hasher = new InterceptingHasher(() => ChangeAccount(app.ConnectionString, change, app.Clock.GetUtcNow().AddMinutes(15)));
        await using var intercepted = new AppFactory(
            app.ConnectionString, services => services.AddSingleton<IPasswordHasher<AppUser>>(hasher));
        using var browser = intercepted.CreateBrowser();

        var response = await browser.LogInAsync("mert", PostgresFixture.Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, hasher.Calls);
        Assert.False(await browser.IsLoggedInAsync());
    }

    [Fact]
    public async Task IdentityLockoutOptions_Always_MatchTheLoginRules()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();

        var lockout = app.Services.GetRequiredService<IOptions<IdentityOptions>>().Value.Lockout;

        Assert.Equal(5, lockout.MaxFailedAccessAttempts);
        Assert.Equal(TimeSpan.FromMinutes(15), lockout.DefaultLockoutTimeSpan);
    }

    private static void ChangeAccount(string connectionString, string change, DateTimeOffset until)
    {
        using var connection = new NpgsqlConnection(connectionString);
        connection.Open();
        using var command = new NpgsqlCommand(
            $"SET lock_timeout = '2s'; UPDATE users SET {change} WHERE normalized_user_name = 'MERT'", connection);
        command.Parameters.AddWithValue("until", until);
        command.ExecuteNonQuery();
    }

    private sealed class InterceptingHasher(Action duringVerification) : PasswordHasher<AppUser>
    {
        public int Calls { get; private set; }

        public override PasswordVerificationResult VerifyHashedPassword(
            AppUser user, string hashedPassword, string providedPassword)
        {
            Calls++;
            duringVerification();
            return base.VerifyHashedPassword(user, hashedPassword, providedPassword);
        }
    }
}
