using System.Net;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using PubLedger.Web.Shared.Cli;

namespace PubLedger.Web.Tests;

/// <summary>Uygulamanın bir örneği: verilen veritabanına bağlı, saati testin elinde.</summary>
public sealed class AppFactory(string connectionString, Action<IServiceCollection>? configure = null) : WebApplicationFactory<Program>
{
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

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:PubLedger", ConnectionString);
        builder.UseSetting("Logging:LogLevel:Microsoft.Hosting.Lifetime", "Warning");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
            configure?.Invoke(services);
        });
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

    public static async Task<HttpResponseMessage> LogOutAsync(this HttpClient browser) =>
        await browser.PostFormAsync("/cikis", await browser.GetTokenAsync("/"));

    public static async Task<bool> IsLoggedInAsync(this HttpClient browser) =>
        (await browser.GetAsync(new Uri("/", UriKind.Relative))).StatusCode == HttpStatusCode.OK;
}
