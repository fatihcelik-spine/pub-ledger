using System.Net;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using PubLedger.Core.Shared;
using PubLedger.Web.Shared.Cli;
using Xunit;

namespace PubLedger.Web.Tests;

/// <summary>Uygulamanın bir örneği: verilen veritabanına bağlı, saati testin elinde.</summary>
public sealed class AppFactory(
    string connectionString, Action<IServiceCollection>? configure = null, string? keyRing = null)
    : WebApplicationFactory<Program>
{
    /// <summary>Verilmezse uygulama kendi geçici anahtarlığını açar ve kapanınca siler.</summary>
    public string KeyRing { get; } = keyRing ?? Directory.CreateTempSubdirectory("pub-ledger-test-").FullName;

    public string ConnectionString { get; } = connectionString;

    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 17, 20, 0, 0, TimeSpan.Zero));

    public Task<CommandResult> RunCommandAsync(params string[] args) => RunCommandAsync([], args);

    /// <param name="passwords">Komutun sorduğu parolalara sırayla verilecek yanıtlar.</param>
    public async Task<CommandResult> RunCommandAsync(string[] passwords, string[] args)
    {
        var answers = new Queue<string>(passwords);
        await using var output = new StringWriter();
        await using var error = new StringWriter();
        var exitCode = await CliCommands.RunAsync(Services, args, output, error, _ => answers.TryDequeue(out var answer) ? answer : null);
        return new CommandResult(exitCode, output.ToString(), error.ToString());
    }

    public Task<CommandResult> AddUserAsync(string userName, string displayName, string role, string password) =>
        RunCommandAsync(
            [password, password],
            ["user", "add", "--username", userName, "--name", displayName, "--role", role]);

    public HttpClient CreateBrowser() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
    });

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (keyRing is null && Directory.Exists(KeyRing))
        {
            Directory.Delete(KeyRing, recursive: true);
        }

        GC.SuppressFinalize(this);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:PubLedger", ConnectionString);
        builder.UseSetting("KeyRing:Path", KeyRing);
        builder.UseSetting("Logging:LogLevel:Microsoft.Hosting.Lifetime", "Warning");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            configure?.Invoke(services);
        });
    }
}

/// <summary>Sahip'in elindekiler: telefonu ve kaydettiği kurtarma kodları.</summary>
public sealed record Owner(Authenticator Phone, string[] RecoveryCodes);

/// <summary>Telefondaki doğrulama uygulaması: ekranda yazan anahtarla, testin saatinden kod üretir.</summary>
public sealed class Authenticator(string typedKey, FakeTimeProvider clock)
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public string TypedKey { get; } = typedKey;

    public byte[] Key { get; } = Decode(typedKey);

    /// <param name="offset">Şimdikinden kaç kod önce (−) veya sonra (+).</param>
    public string Code(int offset = 0) => Totp.CodeAt(Key, Totp.StepAt(clock.GetUtcNow()) + offset);

    /// <summary>Kabul penceresindeki hiçbir koda uymayan 6 hane.</summary>
    public string WrongCode() =>
        Enumerable.Range(0, 6).Select(digit => $"{digit}00000")
            .First(code => !Enumerable.Range(-2, 5).Select(Code).Contains(code));

    public void WaitForNextCode() => clock.Advance(TimeSpan.FromSeconds(30));

    private static byte[] Decode(string text)
    {
        var bits = string.Concat(text.Where(c => c != ' ')
            .Select(c => Convert.ToString(Alphabet.IndexOf(c, StringComparison.Ordinal), 2).PadLeft(5, '0')));
        return [.. bits.Chunk(8).Where(chunk => chunk.Length == 8).Select(chunk => Convert.ToByte(new string(chunk), 2))];
    }
}

public sealed record CommandResult(int ExitCode, string Output, string Error);

/// <summary>Testlerin sayfalarla bir tarayıcı gibi konuşması: sayfayı aç, formu doldur, gönder.</summary>
public static class BrowserExtensions
{
    private const string TokenField = "__RequestVerificationToken";

    public static async Task<IHtmlDocument> ReadPageAsync(this HttpResponseMessage response) =>
        await new HtmlParser().ParseDocumentAsync(await response.Content.ReadAsStringAsync());

    public static async Task<string> GetTokenAsync(this HttpClient browser, string page)
    {
        var document = await (await browser.GetAsync(new Uri(page, UriKind.Relative))).ReadPageAsync();
        return ((IHtmlInputElement)document.QuerySelector($"input[name={TokenField}]")!).Value;
    }

    public static Task<HttpResponseMessage> PostFormAsync(
        this HttpClient browser, string address, string token, params (string Name, string Value)[] fields)
    {
        var form = fields.Append((TokenField, token)).Select(field => KeyValuePair.Create(field.Item1, field.Item2));
        return browser.PostAsync(new Uri(address, UriKind.Relative), new FormUrlEncodedContent(form));
    }

    public static async Task<HttpResponseMessage> LogInAsync(
        this HttpClient browser, string userName, string password, string address = "/giris") =>
        await browser.PostFormAsync(
            address, await browser.GetTokenAsync(address), ("UserName", userName), ("Password", password));

    public static async Task<IHtmlDocument> GetPageAsync(this HttpClient browser, string address) =>
        await (await browser.GetAsync(new Uri(address, UriKind.Relative))).ReadPageAsync();

    /// <summary>Formu, bulunduğu sayfanın belirteciyle gönderir.</summary>
    public static async Task<HttpResponseMessage> SubmitAsync(
        this HttpClient browser, string address, params (string Name, string Value)[] fields) =>
        await browser.PostFormAsync(address, await browser.GetTokenAsync(address), fields);

    public static Task<HttpResponseMessage> EnterCodeAsync(this HttpClient browser, string code) =>
        browser.SubmitAsync("/giris/kod", ("Code", code));

    public static Task<HttpResponseMessage> EnterRecoveryCodeAsync(this HttpClient browser, string code) =>
        browser.SubmitAsync("/giris/kurtarma-kodu", ("Code", code));

    /// <summary>Kurulum sayfasındaki anahtarı "telefona" ekler.</summary>
    public static async Task<Authenticator> ScanKeyAsync(
        this HttpClient browser, FakeTimeProvider clock, string address = "/giris/kurulum") =>
        new((await browser.GetPageAsync(address)).QuerySelector("#authenticator-key")!.TextContent, clock);

    public static async Task<string[]> ReadRecoveryCodesAsync(
        this HttpClient browser, string address = "/giris/kurulum/kodlar") =>
        [.. (await browser.GetPageAsync(address)).QuerySelectorAll("#recovery-codes code").Select(code => code.TextContent)];

    /// <summary>idil'in ilk girişi: parola, telefon, kurtarma kodları. Tarayıcı oturumlu kalır.</summary>
    public static async Task<Owner> SetUpOwnerAsync(this HttpClient browser, FakeTimeProvider clock)
    {
        await browser.LogInAsync("idil", PostgresFixture.Password);
        var phone = await browser.ScanKeyAsync(clock);
        await browser.SubmitAsync("/giris/kurulum", ("Code", phone.Code()));
        var codes = await browser.ReadRecoveryCodesAsync();
        await browser.SubmitAsync("/giris/kurulum/kodlar");
        Assert.True(await browser.IsLoggedInAsync());
        return new Owner(phone, codes);
    }

    /// <summary>İki adımla giriş. Önceki kod bir daha geçmediği için saat bir kod ileri alınır.</summary>
    public static async Task<HttpResponseMessage> LogInAsOwnerAsync(this HttpClient browser, Owner owner)
    {
        owner.Phone.WaitForNextCode();
        await browser.LogInAsync("idil", PostgresFixture.Password);
        return await browser.EnterCodeAsync(owner.Phone.Code());
    }

    public static async Task<HttpResponseMessage> LogOutAsync(this HttpClient browser) =>
        await browser.PostFormAsync("/cikis", await browser.GetTokenAsync("/"));

    public static async Task<bool> IsLoggedInAsync(this HttpClient browser) =>
        (await browser.GetAsync(new Uri("/", UriKind.Relative))).StatusCode == HttpStatusCode.OK;
}
