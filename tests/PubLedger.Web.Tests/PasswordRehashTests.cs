using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PubLedger.Web.Shared.Data;
using Xunit;

namespace PubLedger.Web.Tests;

[Collection(PostgresGroup.Name)]
[Trait("Category", "Integration")]
public class PasswordRehashTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData("mert")]
    [InlineData("idil")]
    public async Task Login_WithAnOldHash_RenewsItAndKeepsOtherSessions(string userName)
    {
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var other = app.CreateBrowser();
        await LogInAsync(other, userName, owner);
        var oldHash = await StoreOldHashAsync(app, userName);
        using var browser = app.CreateBrowser();

        await LogInAsync(browser, userName, owner);

        Assert.True(await browser.IsLoggedInAsync());
        var newHash = await ReadHashAsync(app, userName);
        Assert.NotEqual(oldHash, newHash);
        Assert.Equal(
            PasswordVerificationResult.Success,
            new PasswordHasher<AppUser>().VerifyHashedPassword(new AppUser(), newHash, PostgresFixture.Password));
        app.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.True(await other.IsLoggedInAsync());
        using var next = app.CreateBrowser();
        await LogInAsync(next, userName, owner);
        Assert.True(await next.IsLoggedInAsync());
        // Güncel özet yeniden yazılmaz.
        Assert.Equal(newHash, await ReadHashAsync(app, userName));
    }

    [Fact]
    public async Task Login_WithWrongPassword_KeepsTheOldHash()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        var oldHash = await StoreOldHashAsync(app, "mert");
        using var browser = app.CreateBrowser();

        await browser.LogInAsync("mert", "yanlis bir parola");

        Assert.Equal(oldHash, await ReadHashAsync(app, "mert"));
    }

    private static Task<HttpResponseMessage> LogInAsync(HttpClient browser, string userName, Owner owner) =>
        userName == "idil"
            ? browser.LogInAsOwnerAsync(owner)
            : browser.LogInAsync(userName, PostgresFixture.Password);

    private static async Task<string> StoreOldHashAsync(AppFactory app, string userName)
    {
        var oldSetting = Options.Create(new PasswordHasherOptions { IterationCount = 1000 });
        var hash = new PasswordHasher<AppUser>(oldSetting).HashPassword(new AppUser(), PostgresFixture.Password);
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users
            .Where(user => user.UserName == userName)
            .ExecuteUpdateAsync(
                update => update.SetProperty(user => user.PasswordHash, hash), TestContext.Current.CancellationToken);
        return hash;
    }

    private static async Task<string> ReadHashAsync(AppFactory app, string userName)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users
            .Where(user => user.UserName == userName)
            .Select(user => user.PasswordHash)
            .SingleAsync(TestContext.Current.CancellationToken))!;
    }
}
