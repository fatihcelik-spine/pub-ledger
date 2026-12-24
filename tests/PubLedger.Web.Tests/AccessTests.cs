using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.StaticAssets;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace PubLedger.Web.Tests;

[Collection(PostgresGroup.Name)]
[Trait("Category", "Integration")]
public class AccessTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData("/")]
    [InlineData("/cikis")]
    [InlineData("/olmayan-sayfa?x=1")]
    [InlineData("/Identity/Account/Register")]
    public async Task Get_WhenAnonymous_RedirectsToLoginWithReturnAddress(string address)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();

        var response = await browser.GetAsync(new Uri(address, UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(
            $"https://localhost/giris?donus={Uri.EscapeDataString(address)}",
            response.Headers.Location?.OriginalString);
        Assert.Equal("", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ErrorPage_WhenOpenedDirectly_ShowsNothing()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();

        var response = await browser.GetAsync(new Uri("/hata", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task AnonymousEndpoints_Always_AreExactlyLoginErrorAndStaticFiles()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();

        var anonymous = app.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .ToList();
        Assert.All(
            anonymous.Where(endpoint => endpoint.Metadata.GetMetadata<PageActionDescriptor>() is null),
            endpoint => Assert.NotNull(endpoint.Metadata.GetMetadata<StaticAssetDescriptor>()));
        var anonymousPages = anonymous
            .Select(endpoint => endpoint.Metadata.GetMetadata<PageActionDescriptor>()?.ViewEnginePath)
            .OfType<string>()
            .Distinct()
            .Order(StringComparer.Ordinal);

        Assert.Equal(["/Shared/Pages/Error", "/Shared/Pages/Login"], anonymousPages);
    }

    [Fact]
    public async Task Stylesheet_WhenAnonymous_IsServed()
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();

        var response = await browser.GetAsync(new Uri("/css/site.css", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/css", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("/olmayan-sayfa?x=1", "/olmayan-sayfa?x=1")]
    [InlineData("https://kotu.example/", "/")]
    [InlineData("//kotu.example/", "/")]
    [InlineData("/\\kotu.example/", "/")]
    [InlineData("", "/")]
    public async Task Login_WithReturnAddress_GoesThereOnlyWhenLocal(string returnAddress, string expected)
    {
        await using var app = await postgres.CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();

        var response = await browser.LogInAsync(
            "mert", PostgresFixture.Password, $"/giris?donus={Uri.EscapeDataString(returnAddress)}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(expected, response.Headers.Location?.OriginalString);
    }
}
