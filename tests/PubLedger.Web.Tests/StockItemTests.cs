using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.RazorPages.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace PubLedger.Web.Tests;

[Collection(PostgresGroup.Name)]
[Trait("Category", "Integration")]
public class StockItemTests(PostgresFixture postgres)
{
    private const string List = "/stok-kalemleri";
    private const string Form = "/stok-kalemleri/kalem";
    private const string Taken = "Bu adda bir stok kalemi zaten var.";
    private const string TakenByPassive = "Bu adda pasif bir stok kalemi var. Listeden yeniden aktife alabilirsiniz.";
    private const string Required = "Bu alan zorunludur.";
    private const string TooLong = "Ad en fazla 100 karakter olabilir.";

    [Theory]
    [InlineData("Sahip")]
    [InlineData("Müdür")]
    [Trait("BR", "BR-10")]
    public async Task Add_ByEachRole_ListsItemWithUnit(string role)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = await LogInAsync(app, role);
        var home = await browser.GetPageAsync("/");
        Assert.Equal(List, home.QuerySelectorAll("a").Single(link => link.TextContent == "Stok kalemleri").GetAttribute("href"));
        Assert.Equal(Form, (await browser.GetPageAsync(List)).QuerySelector("a.button")?.GetAttribute("href"));

        foreach (var (name, unit) in new[] { ("Votka", "ml"), ("Şeker", "g"), ("Limon", "adet") })
        {
            var response = await browser.SubmitAsync(Form, ("Name", name), ("Unit", unit));

            Assert.Equal(List, response.Headers.Location?.OriginalString);
            Assert.Equal("Stok kalemi eklendi.", Message(await browser.GetPageAsync(List)));
        }

        var list = await browser.GetPageAsync(List);
        Assert.Equal(["Limon adet", "Şeker g", "Votka ml"], Items(list, "active"));
        Assert.Null(Message(list));
    }

    [Fact]
    public async Task List_WithTurkishNames_IsInAlphabeticalOrder()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = await LogInAsync(app);
        foreach (var name in new[] { "Tonik", "İncir", "Şeker", "Çilek", "Işıl", "Cin" })
        {
            await AddAsync(browser, name);
        }

        string[] expected = ["Cin ml", "Çilek ml", "Işıl ml", "İncir ml", "Şeker ml", "Tonik ml"];
        Assert.Equal(expected, Items(await browser.GetPageAsync(List), "active"));

        for (var id = 1; id <= expected.Length; id++)
        {
            await SetActiveAsync(browser, id, false);
        }

        Assert.Equal(expected, Items(await browser.GetPageAsync(List), "passive"));
    }

    [Fact]
    public async Task List_WhenEmptyOrOnlyPassive_SaysSo()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = await LogInAsync(app);

        var empty = await browser.GetPageAsync(List);
        Assert.Equal("Henüz stok kalemi yok.", empty.QuerySelector("#no-items")?.TextContent);
        Assert.Equal("Yeni kalem", empty.QuerySelector("a.button")?.TextContent);
        Assert.Null(empty.QuerySelector("h2"));

        var id = await AddAsync(browser, "Votka");
        var active = await browser.GetPageAsync(List);
        Assert.Null(active.QuerySelector("#no-items"));
        Assert.Null(active.QuerySelector("h2"));

        await SetActiveAsync(browser, id, false);
        var passive = await browser.GetPageAsync(List);
        Assert.Equal("Aktif stok kalemi yok.", passive.QuerySelector("#no-items")?.TextContent);
        Assert.Equal("Pasif kalemler", passive.QuerySelector("h2")?.TextContent);
    }

    [Theory]
    [InlineData("", "ml", Required, "")]
    [InlineData("   ", "ml", Required, "")]
    [InlineData("Votka", "", "", Required)]
    [InlineData("Votka", null, "", Required)]
    [InlineData("", "", Required, Required)]
    [InlineData("Votka", "kg", "", "Geçerli bir temel birim seçin.")]
    [InlineData("101", "g", TooLong, "")]
    [Trait("BR", "BR-10")]
    public async Task Add_WhenInvalid_ShowsFieldErrorAndSavesNothing(string name, string? unit, string nameError, string unitError)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = await LogInAsync(app);
        var typed = name == "101" ? new string('a', 101) : name;
        (string, string)[] fields = unit is null ? [("Name", typed)] : [("Name", typed), ("Unit", unit)];

        var page = await (await browser.SubmitAsync(Form, fields)).ReadPageAsync();

        AssertRejected(page, nameError, unitError);
        Assert.Equal(typed, ((IHtmlInputElement)page.QuerySelector("#Name")!).Value);
        Assert.Equal(unit == "kg" ? "" : unit ?? "", ((IHtmlSelectElement)page.QuerySelector("#Unit")!).Value);
        Assert.NotNull((await browser.GetPageAsync(List)).QuerySelector("#no-items"));
    }

    [Fact]
    public async Task Add_WithHundredCharacters_IsSaved()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = await LogInAsync(app);
        var name = new string('a', 49) + " " + new string('b', 50);

        await AddAsync(browser, new string('ş', 100));
        await AddAsync(browser, "   " + name.Replace(" ", "     ", StringComparison.Ordinal) + "   ");

        Assert.Equal([$"{name} ml", $"{new string('ş', 100)} ml"], Items(await browser.GetPageAsync(List), "active"));
    }

    [Theory]
    [InlineData(" ", "g", Required, "")]
    [InlineData("Cin", "", "", Required)]
    [InlineData("Cin", "litre", "", "Geçerli bir temel birim seçin.")]
    [Trait("BR", "BR-10")]
    public async Task Edit_WhenInvalid_ChangesNothing(string name, string unit, string nameError, string unitError)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = await LogInAsync(app);
        var id = await AddAsync(browser, "Votka");

        var page = await (await browser.SubmitAsync($"{Form}/{id}", ("Name", name), ("Unit", unit))).ReadPageAsync();

        AssertRejected(page, nameError, unitError);
        Assert.Equal(["Votka ml"], Items(await browser.GetPageAsync(List), "active"));
    }

    [Theory]
    [InlineData("LİMON", true, Taken)]
    [InlineData(" limon ", true, Taken)]
    [InlineData("LİMON", false, TakenByPassive)]
    [Trait("BR", "BR-10")]
    public async Task Save_WhenNameIsTaken_IsRejected(string name, bool active, string message)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = await LogInAsync(app);
        var lemon = await AddAsync(browser, "Limon");
        var other = await AddAsync(browser, "  Beyaz   Rom ");
        await SetActiveAsync(browser, lemon, active);

        foreach (var address in new[] { Form, $"{Form}/{other}" })
        {
            var page = await (await browser.SubmitAsync(address, ("Name", name), ("Unit", "g"))).ReadPageAsync();
            AssertRejected(page, message, "");
            Assert.Equal(name, ((IHtmlInputElement)page.QuerySelector("#Name")!).Value);
        }

        var list = await browser.GetPageAsync(List);
        Assert.Equal(active ? ["Beyaz Rom ml", "Limon ml"] : ["Beyaz Rom ml"], Items(list, "active"));
        Assert.Equal(active ? [] : ["Limon ml"], Items(list, "passive"));
    }

    [Fact]
    [Trait("BR", "BR-10")]
    public async Task Add_WithDottedAndDotlessI_KeepsBoth()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = await LogInAsync(app);

        await AddAsync(browser, "Ilık");
        await AddAsync(browser, "İlik");

        Assert.Equal(["Ilık ml", "İlik ml"], Items(await browser.GetPageAsync(List), "active"));
    }

    /// <summary>Rakip kayıt açık transaction'da bekler: istek ön denetimi geçer, benzersiz indekste durur.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("BR", "BR-10")]
    public async Task Save_WhenSameNameIsSavedAtTheSameTime_ReportsNameTaken(bool editing)
    {
        var cancellation = TestContext.Current.CancellationToken;
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = await LogInAsync(app);
        var address = editing ? $"{Form}/{await AddAsync(browser, "Votka")}" : Form;
        var token = await browser.GetTokenAsync(address);
        await using var rival = new NpgsqlConnection(app.ConnectionString);
        await rival.OpenAsync(cancellation);
        await using var transaction = await rival.BeginTransactionAsync(cancellation);
        await ExecuteAsync(
            rival, "INSERT INTO stock_items (name, name_key, base_unit, is_active) VALUES ('Limon', 'LİMON', 'adet', true)");

        var request = browser.PostFormAsync(address, token, ("Name", "limon"), ("Unit", "g"));
        await WaitUntilBlockedAsync(app.ConnectionString, request);
        await transaction.CommitAsync(cancellation);

        AssertRejected(await (await request).ReadPageAsync(), Taken, "");
        Assert.Equal(
            editing ? ["Limon adet", "Votka ml"] : ["Limon adet"], Items(await browser.GetPageAsync(List), "active"));
    }

    [Theory]
    [InlineData("Sahip")]
    [InlineData("Müdür")]
    [Trait("BR", "BR-10")]
    public async Task Edit_ByEachRole_ChangesNameAndUnit(string role)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = await LogInAsync(app, role);
        var id = await AddAsync(browser, "Votka");
        var address = (await browser.GetPageAsync(List)).QuerySelector("#active-items a")!.GetAttribute("href")!;
        Assert.Equal($"{Form}/{id}", address);
        var form = await browser.GetPageAsync(address);
        Assert.Equal("Votka", ((IHtmlInputElement)form.QuerySelector("#Name")!).Value);
        Assert.Equal("ml", ((IHtmlSelectElement)form.QuerySelector("#Unit")!).Value);

        var response = await browser.SubmitAsync(address, ("Name", "Limon"), ("Unit", "adet"));

        Assert.Equal(List, response.Headers.Location?.OriginalString);
        var list = await browser.GetPageAsync(List);
        Assert.Equal("Stok kalemi güncellendi.", Message(list));
        Assert.Equal(["Limon adet"], Items(list, "active"));
    }

    [Theory]
    [InlineData("Limon")]
    [InlineData("LİMON")]
    public async Task Edit_KeepingOwnName_IsSaved(string name)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = await LogInAsync(app);
        var id = await AddAsync(browser, "Limon");

        await browser.SubmitAsync($"{Form}/{id}", ("Name", name), ("Unit", "g"));

        Assert.Equal([$"{name} g"], Items(await browser.GetPageAsync(List), "active"));
    }

    [Theory]
    [InlineData("Sahip")]
    [InlineData("Müdür")]
    [Trait("BR", "BR-10")]
    public async Task SetActive_ByEachRole_MovesItemBetweenSections(string role)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = await LogInAsync(app, role);
        await AddAsync(browser, "Votka");
        await AddAsync(browser, "Cin");

        await PressAsync(browser, "Pasife al: Votka");
        var list = await browser.GetPageAsync(List);
        Assert.Equal("Stok kalemi pasife alındı.", Message(list));
        Assert.Equal(["Cin ml"], Items(list, "active"));
        Assert.Equal(["Votka ml"], Items(list, "passive"));

        await PressAsync(browser, "Aktife al: Votka");
        list = await browser.GetPageAsync(List);
        Assert.Equal("Stok kalemi aktife alındı.", Message(list));
        Assert.Equal(["Cin ml", "Votka ml"], Items(list, "active"));
        Assert.Empty(Items(list, "passive"));
    }

    [Theory]
    [InlineData(true, "active")]
    [InlineData(false, "passive")]
    [Trait("BR", "BR-10")]
    public async Task SetActive_WhenRepeated_ChangesNothing(bool active, string section)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = await LogInAsync(app);
        var id = await AddAsync(browser, "Votka");

        await SetActiveAsync(browser, id, active);
        await SetActiveAsync(browser, id, active);

        Assert.Equal(["Votka ml"], Items(await browser.GetPageAsync(List), section));
    }

    [Fact]
    [Trait("BR", "BR-10")]
    public async Task Edit_WhenPassive_StaysPassive()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = await LogInAsync(app);
        var id = await AddAsync(browser, "Votka");
        await SetActiveAsync(browser, id, false);

        await browser.SubmitAsync($"{Form}/{id}", ("Name", "Cin"), ("Unit", "g"));

        var list = await browser.GetPageAsync(List);
        Assert.Equal(["Cin g"], Items(list, "passive"));
        Assert.Empty(Items(list, "active"));
    }

    [Theory]
    [InlineData(List)]
    [InlineData(Form)]
    [InlineData(Form + "/1")]
    public async Task Pages_WhenAnonymous_RedirectToLogin(string address)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var member = await LogInAsync(app);
        await AddAsync(member, "Votka");
        using var browser = app.CreateBrowser();

        var response = await browser.GetAsync(new Uri(address, UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(
            $"https://localhost/giris?donus={Uri.EscapeDataString(address)}", response.Headers.Location?.OriginalString);
        Assert.Equal("", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Post_WithoutToken_IsRejectedAndChangesNothing()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = await LogInAsync(app);
        await AddAsync(browser, "Votka");
        var passive = await AddAsync(browser, "Cin");
        await SetActiveAsync(browser, passive, false);

        foreach (var address in new[] { Form, $"{Form}/1", $"{List}?handler=Deactivate&id=1", $"{List}?handler=Activate&id={passive}" })
        {
            var response = await browser.PostFormAsync(address, "", ("Name", "Rom"), ("Unit", "g"));
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        var list = await browser.GetPageAsync(List);
        Assert.Equal(["Votka ml"], Items(list, "active"));
        Assert.Equal(["Cin ml"], Items(list, "passive"));
    }

    [Fact]
    public async Task UnknownItem_Always_IsNotFound()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = await LogInAsync(app);
        var token = await browser.GetTokenAsync(Form);

        var responses = new[]
        {
            await browser.GetAsync(new Uri($"{Form}/999", UriKind.Relative), TestContext.Current.CancellationToken),
            await browser.PostFormAsync($"{Form}/999", token, ("Name", "Rom"), ("Unit", "g")),
            await browser.PostFormAsync($"{List}?handler=Deactivate&id=999", token),
            await browser.PostFormAsync($"{List}?handler=Activate&id=999", token),
        };

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.NotFound, response.StatusCode));
        Assert.NotNull((await browser.GetPageAsync(List)).QuerySelector("#no-items"));
    }

    [Fact]
    public async Task StockItemPages_Always_OfferNoDelete()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        var loader = app.Services.GetRequiredService<PageLoader>();
        var handlers = new List<string>();
        foreach (var page in app.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Select(endpoint => endpoint.Metadata.GetMetadata<PageActionDescriptor>())
            .OfType<PageActionDescriptor>()
            .Where(page => page.ViewEnginePath.StartsWith("/Inventory/", StringComparison.Ordinal))
            .DistinctBy(page => page.ViewEnginePath))
        {
            var compiled = await loader.LoadAsync(page, EndpointMetadataCollection.Empty);
            handlers.AddRange(compiled.HandlerMethods.Select(handler => handler.MethodInfo.Name));
        }

        Assert.Equal(
            ["OnGetAsync", "OnGetAsync", "OnPostActivateAsync", "OnPostAsync", "OnPostDeactivateAsync"],
            handlers.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Name_WithMarkup_IsShownAsTyped()
    {
        const string name = "<b>Rom</b> & \"Kola\"";
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = await LogInAsync(app);

        var id = await AddAsync(browser, name);

        var list = await browser.GetPageAsync(List);
        Assert.Equal([$"{name} ml"], Items(list, "active"));
        Assert.Null(list.QuerySelector("b"));
        Assert.Equal($"Düzenle: {name}", list.QuerySelector("#active-items a")?.GetAttribute("aria-label"));
        var form = await browser.GetPageAsync($"{Form}/{id}");
        Assert.Equal(name, ((IHtmlInputElement)form.QuerySelector("#Name")!).Value);
    }

    private static async Task<HttpClient> LogInAsync(AppFactory app, string role = "Müdür")
    {
        var browser = app.CreateBrowser();
        if (role == "Sahip")
        {
            await browser.SetUpOwnerAsync(app.Clock);
        }
        else
        {
            await browser.LogInAsync("mert", PostgresFixture.Password);
        }

        return browser;
    }

    /// <summary>ml birimli kalem ekler; kimliğini listedeki düzenleme bağlantısından okur.</summary>
    private static async Task<long> AddAsync(HttpClient browser, string name)
    {
        var known = Links(await browser.GetPageAsync(List));
        var response = await browser.SubmitAsync(Form, ("Name", name), ("Unit", "ml"));
        Assert.Equal(List, response.Headers.Location?.OriginalString);
        var added = Links(await browser.GetPageAsync(List)).Except(known).Single();
        return long.Parse(added[(added.LastIndexOf('/') + 1)..], System.Globalization.CultureInfo.InvariantCulture);

        static List<string> Links(IHtmlDocument list) =>
            [.. list.QuerySelectorAll(".items a").Select(link => link.GetAttribute("href")!)];
    }

    private static async Task SetActiveAsync(HttpClient browser, long id, bool active)
    {
        var token = await browser.GetTokenAsync(Form);
        var response = await browser.PostFormAsync($"{List}?handler={(active ? "Activate" : "Deactivate")}&id={id}", token);
        Assert.Equal(List, response.Headers.Location?.OriginalString);
    }

    /// <summary>Listedeki düğmeye, erişilebilir adıyla bulup kendi formundan basar.</summary>
    private static async Task PressAsync(HttpClient browser, string label)
    {
        var button = (await browser.GetPageAsync(List)).QuerySelectorAll("button")
            .Single(button => button.GetAttribute("aria-label") == label);
        var form = button.Closest("form")!;
        var token = ((IHtmlInputElement)form.QuerySelector("input[name=__RequestVerificationToken]")!).Value;
        await browser.PostFormAsync(form.GetAttribute("action")!, token);
    }

    private static string? Message(IHtmlDocument list) => list.QuerySelector("#stock-item-message")?.TextContent;

    private static string[] Items(IHtmlDocument list, string section) =>
        [.. list.QuerySelectorAll($"#{section}-items .item").Select(item => item.TextContent)];

    private static void AssertRejected(IHtmlDocument page, string nameError, string unitError)
    {
        Assert.Equal(nameError, page.QuerySelector("#Name-error")?.TextContent);
        Assert.Equal(unitError, page.QuerySelector("#Unit-error")?.TextContent);
    }

    private static async Task WaitUntilBlockedAsync(string connectionString, Task request)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        for (var attempt = 0; attempt < 200; attempt++)
        {
            Assert.False(request.IsCompleted, "İstek benzersiz indekste beklemeden bitti.");
            await using var command = new NpgsqlCommand(
                "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'",
                connection);
            if ((long)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))! > 0)
            {
                return;
            }

            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        Assert.Fail("İstek 10 saniyede benzersiz indekste beklemeye geçmedi.");
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }
}
