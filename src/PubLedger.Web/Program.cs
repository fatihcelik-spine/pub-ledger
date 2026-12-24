using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using PubLedger.Web.Inventory;
using PubLedger.Web.Shared.Cli;
using PubLedger.Web.Shared.Data;
using PubLedger.Web.Shared.Identity;

var builder = WebApplication.CreateBuilder(args);
if (CliCommands.IsCommand(args))
{
    // Komut kendi mesajını yazar; teknik loglar onu gizlemesin.
    builder.Logging.ClearProviders();
}

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<AppDbContext>(options => options
    .UseNpgsql(builder.Configuration.GetConnectionString("PubLedger"))
    .UseSnakeCaseNamingConvention());
builder.Services.AddPubLedgerIdentity(builder.Configuration);
builder.Services.AddScoped<StockItemService>();

// Sayfalar modül klasörlerindedir (docs/architecture.md): <Module>/Pages.
builder.Services.AddRazorPages(options => options.RootDirectory = "/");
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options.DefaultRequestCulture = new RequestCulture("tr-TR");
    options.SupportedCultures = options.SupportedUICultures = [new("tr-TR")];
    options.RequestCultureProviders.Clear();
});

var app = builder.Build();

if (CliCommands.IsCommand(args))
{
    return await CliCommands.RunAsync(app.Services, args, Console.Out, Console.Error, ConsolePasswordReader.Read);
}

app.RequireKeyRing();

// Yeni kapsam: ilk denemede hata veren kimlik doğrulama sonucu hata sayfasına taşınmaz.
app.UseExceptionHandler(new ExceptionHandlerOptions { ExceptionHandlingPath = "/hata", CreateScopeForErrors = true });
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRequestLocalization();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
// ShortCircuit: stil dosyası kimlik doğrulamaya (dolayısıyla veritabanına) uğramaz; hata sayfası da stilli kalır.
app.MapStaticAssets().AllowAnonymous().ShortCircuit();
app.MapRazorPages();

await app.RunAsync();
return CliCommands.Success;
