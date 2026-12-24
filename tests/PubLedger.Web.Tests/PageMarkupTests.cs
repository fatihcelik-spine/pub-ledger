using AngleSharp.Html.Dom;
using Xunit;

namespace PubLedger.Web.Tests;

[Collection(PostgresGroup.Name)]
[Trait("Category", "Integration")]
public class PageMarkupTests(PostgresFixture postgres)
{
    [Fact]
    public async Task LoginPage_Always_IsLabelledTurkishAndMobileReady()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();

        var response = await browser.GetAsync(new Uri("/giris", UriKind.Relative), TestContext.Current.CancellationToken);

        var page = await response.ReadPageAsync();
        Assert.Equal("tr", page.DocumentElement.GetAttribute("lang"));
        Assert.Equal(
            "width=device-width, initial-scale=1",
            page.QuerySelector("meta[name=viewport]")?.GetAttribute("content"));
        AssertField(page, "UserName", "Kullanıcı adı", "text", "username");
        AssertField(page, "Password", "Parola", "password", "current-password");
        Assert.Equal("Giriş yap", page.QuerySelector("button[type=submit]")?.TextContent);
        Assert.Null(page.QuerySelector("#login-error"));
        // Pozitif tabindex klavye sırasını bozar.
        Assert.Empty(page.QuerySelectorAll("[tabindex]"));
    }

    private static void AssertField(IHtmlDocument page, string id, string label, string type, string autocomplete)
    {
        var input = (IHtmlInputElement)page.QuerySelector($"#{id}")!;
        Assert.Equal(type, input.Type);
        Assert.Equal(autocomplete, input.GetAttribute("autocomplete"));
        Assert.Equal(label, page.QuerySelector($"label[for={id}]")?.TextContent);
        Assert.NotNull(page.GetElementById(input.GetAttribute("aria-describedby")!));
    }
}
