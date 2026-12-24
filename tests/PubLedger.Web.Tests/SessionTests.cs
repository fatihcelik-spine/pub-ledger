using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PubLedger.Web.Shared.Data;
using Xunit;

namespace PubLedger.Web.Tests;

[Collection(PostgresGroup.Name)]
[Trait("Category", "Integration")]
public class SessionTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Logout_Always_EndsTheSession()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("mert", PostgresFixture.Password);
        Assert.True(await browser.IsLoggedInAsync());

        var response = await browser.LogOutAsync();

        Assert.Equal("/giris", response.Headers.Location?.OriginalString);
        Assert.False(await browser.IsLoggedInAsync());
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(1, false)]
    public async Task Session_AroundTwelveIdleHours_EndsOnlyAfterTheLimit(int minutesFromLimit, bool expected)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("mert", PostgresFixture.Password);

        app.Clock.Advance(TimeSpan.FromHours(12) + TimeSpan.FromMinutes(minutesFromLimit));

        Assert.Equal(expected, await browser.IsLoggedInAsync());
    }

    [Theory]
    [InlineData(20)]
    [InlineData(300)]
    public async Task Session_WithEarlyRequest_IsExtendedFromThatRequest(int minutesUntilRequest)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("mert", PostgresFixture.Password);

        app.Clock.Advance(TimeSpan.FromMinutes(minutesUntilRequest));
        Assert.True(await browser.IsLoggedInAsync());
        app.Clock.Advance(TimeSpan.FromHours(12) - TimeSpan.FromMinutes(5));

        Assert.True(await browser.IsLoggedInAsync());
    }

    [Fact]
    public async Task SessionCookie_Always_HasSecurityAttributesAndNoFixedExpiry()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();

        var response = await browser.LogInAsync("mert", PostgresFixture.Password);

        var cookie = Assert.Single(
            response.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith("publedger=", StringComparison.Ordinal));
        var attributes = cookie.Split("; ").Skip(1).ToList();
        Assert.Contains("secure", attributes);
        Assert.Contains("httponly", attributes);
        Assert.Contains("samesite=lax", attributes);
        Assert.DoesNotContain(attributes, attribute => attribute.StartsWith("expires", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Login_WithoutAntiforgeryToken_IsRejected()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();

        var response = await browser.PostFormAsync(
            "/giris", token: "", ("UserName", "mert"), ("Password", PostgresFixture.Password));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(await browser.IsLoggedInAsync());
    }

    [Fact]
    public async Task Logout_WithoutAntiforgeryToken_IsRejectedAndKeepsTheSession()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("mert", PostgresFixture.Password);

        var response = await browser.PostFormAsync("/cikis", token: "");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(await browser.IsLoggedInAsync());
    }

    [Fact]
    public async Task Session_WhenSecurityStampChanges_EndsEvenIfActive()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("mert", PostgresFixture.Password);
        app.Clock.Advance(TimeSpan.FromMinutes(20));
        Assert.True(await browser.IsLoggedInAsync());

        await using (var scope = app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users
                .ExecuteUpdateAsync(
                    update => update.SetProperty(user => user.SecurityStamp, "degisti"),
                    TestContext.Current.CancellationToken);
        }

        app.Clock.Advance(TimeSpan.FromMinutes(20));
        Assert.False(await browser.IsLoggedInAsync());
    }
}
