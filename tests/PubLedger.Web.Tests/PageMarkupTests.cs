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

    [Fact]
    public async Task SetupPages_Always_AreLabelledAndReportMissingFields()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("idil", PostgresFixture.Password);

        var setup = await browser.GetPageAsync("/giris/kurulum");
        AssertCodeField(setup, "Doğrulama kodu", "one-time-code", "Doğrula");
        Assert.Equal("numeric", setup.QuerySelector("#Code")?.GetAttribute("inputmode"));
        Assert.NotNull(setup.QuerySelector("svg[role=img][aria-label] path[d]"));
        Assert.Matches("^([A-Z2-7]{4} ?){8}$", setup.QuerySelector("#authenticator-key")!.TextContent);
        await AssertMissingAsync(browser, "/giris/kurulum", "Code");

        var phone = await browser.ScanKeyAsync(app.Clock);
        await browser.SubmitAsync("/giris/kurulum", ("Code", phone.Code()));
        var codes = await browser.GetPageAsync("/giris/kurulum/kodlar");
        Assert.Equal("Kodları kaydettim", codes.QuerySelector("button[type=submit]")?.TextContent);
        Assert.Equal(
            "Bu kodlar bir daha gösterilmez. Telefonunuzdan ayrı bir yerde saklayın.",
            codes.QuerySelector(".notice")?.TextContent);
        AssertKeyboardOrder(codes);
    }

    [Fact]
    public async Task CodePages_Always_AreLabelledLinkedAndReportMissingFields()
    {
        var (app, _) = await postgres.CreateAppWithOwnerAsync();
        await using var __ = app;
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("idil", PostgresFixture.Password);

        var code = await browser.GetPageAsync("/giris/kod");
        AssertCodeField(code, "Doğrulama kodu", "one-time-code", "Giriş yap");
        Assert.Equal("numeric", code.QuerySelector("#Code")?.GetAttribute("inputmode"));
        Assert.Equal("Kurtarma kodu kullan", code.QuerySelector("a[href='/giris/kurtarma-kodu']")?.TextContent);
        Assert.Equal("Vazgeç", code.QuerySelector("button.secondary")?.TextContent);
        await AssertMissingAsync(browser, "/giris/kod", "Code");

        var recovery = await browser.GetPageAsync("/giris/kurtarma-kodu");
        AssertCodeField(recovery, "Kurtarma kodu", "off", "Giriş yap");
        Assert.Equal("Doğrulama kodu kullan", recovery.QuerySelector("a[href='/giris/kod']")?.TextContent);
        Assert.Equal("Vazgeç", recovery.QuerySelector("button.secondary")?.TextContent);
        await AssertMissingAsync(browser, "/giris/kurtarma-kodu", "Code");
    }

    [Fact]
    public async Task SecurityPages_Always_AreLabelledAndReportMissingFields()
    {
        const string verify = "/guvenlik/onay?islem=telefon";
        var (app, owner) = await postgres.CreateAppWithOwnerAsync();
        await using var _ = app;
        using var browser = app.CreateBrowser();
        await browser.LogInAsOwnerAsync(owner);
        owner.Phone.WaitForNextCode();

        AssertKeyboardOrder(await browser.GetPageAsync("/guvenlik"));
        var page = await browser.GetPageAsync(verify);
        AssertField(page, "Password", "Parola", "password", "current-password");
        AssertCodeField(page, "Doğrulama kodu veya kurtarma kodu", "one-time-code", "Devam et");
        await AssertMissingAsync(browser, verify, "Password", "Code");

        await browser.SubmitAsync(verify, ("Password", PostgresFixture.Password), ("Code", owner.Phone.Code()));
        AssertCodeField(await browser.GetPageAsync("/guvenlik/telefon"), "Doğrulama kodu", "one-time-code", "Doğrula");
        await AssertMissingAsync(browser, "/guvenlik/telefon", "Code");
    }

    [Fact]
    public async Task StockItemPages_Always_AreLabelledAndReportMissingFields()
    {
        const string form = "/stok-kalemleri/kalem";
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();
        await browser.LogInAsync("mert", PostgresFixture.Password);

        var page = await browser.GetPageAsync(form);
        AssertField(page, "Name", "Ad", "text", "off");
        Assert.Equal("Temel birim", page.QuerySelector("label[for=Unit]")?.TextContent);
        var unit = (IHtmlSelectElement)page.QuerySelector("#Unit")!;
        Assert.Equal(["Seçin", "ml", "g", "adet"], unit.Options.Select(option => option.Text));
        Assert.Equal("", unit.Value);
        Assert.NotNull(page.GetElementById(unit.GetAttribute("aria-describedby")!));
        Assert.Equal("Kaydet", page.QuerySelector("button[type=submit]")?.TextContent);
        Assert.Equal("Vazgeç", page.QuerySelector("a[href='/stok-kalemleri']")?.TextContent);
        AssertKeyboardOrder(page);
        await AssertMissingAsync(browser, form, "Name", "Unit");

        await browser.SubmitAsync(form, ("Name", "Votka"), ("Unit", "ml"));
        var list = await browser.GetPageAsync("/stok-kalemleri");
        Assert.Equal("Düzenle: Votka", list.QuerySelector("#active-items a")?.GetAttribute("aria-label"));
        Assert.Equal("Pasife al: Votka", list.QuerySelector("#active-items button")?.GetAttribute("aria-label"));
        AssertKeyboardOrder(list);
    }

    private static void AssertCodeField(IHtmlDocument page, string label, string autocomplete, string button)
    {
        AssertField(page, "Code", label, "text", autocomplete);
        Assert.Equal(button, page.QuerySelector("button[type=submit]")?.TextContent);
        AssertKeyboardOrder(page);
    }

    private static async Task AssertMissingAsync(HttpClient browser, string address, params string[] fields)
    {
        var page = await (await browser.SubmitAsync(
            address, [.. fields.Select(field => (field, ""))])).ReadPageAsync();
        Assert.All(fields, field =>
        {
            Assert.Equal("Bu alan zorunludur.", page.QuerySelector($"#{field}-error")?.TextContent);
            Assert.Equal("true", page.QuerySelector($"#{field}")?.GetAttribute("aria-invalid"));
        });
        Assert.Null(page.QuerySelector("#step-error"));
    }

    private static void AssertKeyboardOrder(IHtmlDocument page) => Assert.Empty(page.QuerySelectorAll("[tabindex]"));

    private static void AssertField(IHtmlDocument page, string id, string label, string type, string autocomplete)
    {
        var input = (IHtmlInputElement)page.QuerySelector($"#{id}")!;
        Assert.Equal(type, input.Type);
        Assert.Equal(autocomplete, input.GetAttribute("autocomplete"));
        Assert.Equal(label, page.QuerySelector($"label[for={id}]")?.TextContent);
        Assert.NotNull(page.GetElementById(input.GetAttribute("aria-describedby")!));
    }
}
