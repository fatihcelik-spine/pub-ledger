using System.Net;
using AngleSharp.Html.Dom;
using Xunit;

namespace PubLedger.Web.Tests;

[Collection(PostgresGroup.Name)]
[Trait("Category", "Integration")]
public class LoginTests(PostgresFixture postgres)
{
    private const string FailureMessage =
        "Kullanıcı adı veya parola hatalı. Art arda 5 hatalı denemede hesap 15 dakika kilitlenir.";

    [Theory]
    [InlineData("idil", "İdil Sahip", "Sahip")]
    [InlineData("İDİL", "İdil Sahip", "Sahip")]
    [InlineData("mert", "Mert Müdür", "Müdür")]
    [InlineData(" Mert ", "Mert Müdür", "Müdür")]
    public async Task Login_WithCorrectPassword_ShowsOwnNameAndRole(string userName, string displayName, string role)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();

        var response = await browser.LogInAsync(userName, PostgresFixture.Password);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        var home = await (await browser.GetAsync(response.Headers.Location, TestContext.Current.CancellationToken)).ReadPageAsync();
        Assert.Equal(displayName, home.QuerySelector("#display-name")?.TextContent);
        Assert.Equal(role, home.QuerySelector("#role")?.TextContent);
        Assert.Equal("Çıkış", home.QuerySelector("form[action='/cikis'] button")?.TextContent);
    }

    [Theory]
    [InlineData("idil", "yanlis bir parola")]
    [InlineData("kimse", PostgresFixture.Password)]
    public async Task Login_WhenRejected_ShowsTheSameMessageAndKeepsOnlyTheUserName(string userName, string password)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();

        var response = await browser.LogInAsync(userName, password);

        await AssertRejectedAsync(response, userName);
        Assert.False(await browser.IsLoggedInAsync());
    }

    [Fact]
    public async Task Login_WhenLocked_ShowsTheSameMessage()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await browser.LogInAsync("idil", "yanlis bir parola");
        }

        var response = await browser.LogInAsync("idil", PostgresFixture.Password);

        await AssertRejectedAsync(response, "idil");
    }

    [Theory]
    [InlineData("", PostgresFixture.Password, "UserName", "Password")]
    [InlineData("idil", "", "Password", "UserName")]
    public async Task Login_WithMissingField_ShowsErrorOnlyUnderThatField(
        string userName, string password, string missing, string filled)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();

        var page = await (await browser.LogInAsync(userName, password)).ReadPageAsync();

        Assert.Equal("Bu alan zorunludur.", page.QuerySelector($"#{missing}-error")?.TextContent);
        Assert.Equal("true", page.QuerySelector($"#{missing}")?.GetAttribute("aria-invalid"));
        Assert.Equal("", page.QuerySelector($"#{filled}-error")?.TextContent);
        Assert.Null(page.QuerySelector("#login-error"));
    }

    private static async Task AssertRejectedAsync(HttpResponseMessage response, string userName)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadPageAsync();
        Assert.Equal(FailureMessage, page.QuerySelector("#login-error")?.TextContent);
        Assert.All(
            ["#UserName", "#Password"],
            field => Assert.Contains(
                "login-error", page.QuerySelector(field)!.GetAttribute("aria-describedby")!.Split(' ')));
        Assert.Equal(userName, ((IHtmlInputElement)page.QuerySelector("#UserName")!).Value);
        Assert.Equal("", ((IHtmlInputElement)page.QuerySelector("#Password")!).Value);
    }
}
