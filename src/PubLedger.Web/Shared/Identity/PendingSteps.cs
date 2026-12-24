using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using PubLedger.Core.Shared;
using PubLedger.Web.Shared.Data;

namespace PubLedger.Web.Shared.Identity;

public enum PendingKind
{
    LoginCode,
    LoginSetup,
    NewPhone,
    NewRecoveryCodes,
}

/// <summary>
/// Henüz tamamlanmamış giriş veya güvenlik değişikliği. Yalnız kendi türünün sayfasında geçer; hesabın
/// damgası değişince geçersizdir. Yeni anahtar ve kodlar onaylanana kadar yalnız burada durur.
/// </summary>
public sealed record PendingStep(
    PendingKind Kind, long UserId, string SecurityStamp, DateTimeOffset ExpiresAt, string ReturnUrl)
{
    public byte[]? NewKey { get; init; }

    /// <summary>Yeni anahtarın doğrulanan kodunun adımı; null ise anahtar henüz doğrulanmadı.</summary>
    public long? VerifiedStep { get; init; }

    public string[] NewRecoveryCodes { get; init; } = [];
}

/// <summary>Yarım kalan adımın şifreli ve kısa ömürlü çerezi. Uygulama oturumu değildir.</summary>
public sealed class PendingSteps(IHttpContextAccessor accessor, TimeProvider clock)
{
    public const string LoginScheme = "PendingLogin";
    public const string ChangeScheme = "PendingChange";
    public const string ChangeCookie = "publedger-degisiklik";
    public const string ExpiredParameter = "sure";
    public const string CodePath = "/giris/kod";
    public const string SetupPath = "/giris/kurulum";
    public const string SetupCodesPath = "/giris/kurulum/kodlar";
    public const string SecurityPath = "/guvenlik";
    public const string NewPhonePath = "/guvenlik/telefon";
    public const string NewCodesPath = "/guvenlik/kodlar";
    public const string ExpiredLoginPath = $"{IdentitySetup.LoginPath}?{ExpiredParameter}=doldu";
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private const string StepClaim = "step";

    private HttpContext Context => accessor.HttpContext!;

    public static void Configure(CookieAuthenticationOptions options, string cookieName)
    {
        options.Cookie.Name = cookieName;
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = Lifetime;
        options.SlidingExpiration = false;
        options.Events.OnValidatePrincipal = context =>
        {
            // Çerez işleyicisi sürenin dolduğu anı hâlâ geçerli sayar.
            var now = context.HttpContext.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
            if (now >= context.Properties.ExpiresUtc)
            {
                context.RejectPrincipal();
            }

            return Task.CompletedTask;
        };
        options.Events.OnRedirectToLogin = context =>
        {
            // Süre şifreli içerikte olduğu için tarayıcı çerezi göndermeyi sürdürür: süresi dolan ayırt edilir.
            context.Response.Redirect(
                context.Request.Cookies.ContainsKey(cookieName) ? ExpiredLoginPath : IdentitySetup.LoginPath);
            return Task.CompletedTask;
        };
    }

    public Task StartAsync(PendingKind kind, AppUser user, string returnUrl)
    {
        var step = new PendingStep(kind, user.Id, user.SecurityStamp!, clock.GetUtcNow() + Lifetime, returnUrl);
        return SaveAsync(kind switch
        {
            PendingKind.LoginSetup or PendingKind.NewPhone => step with { NewKey = Totp.NewKey() },
            PendingKind.NewRecoveryCodes => step with { NewRecoveryCodes = RecoveryCodes.NewSet() },
            _ => step,
        });
    }

    /// <summary>Sürenin sonu değişmez.</summary>
    public Task SaveAsync(PendingStep step)
    {
        // Kullanıcı kimliği, sahte istek belirtecini bu kişiye bağlar.
        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, step.UserId.ToString(CultureInfo.InvariantCulture)),
                new Claim(StepClaim, JsonSerializer.Serialize(step)),
            ],
            SchemeOf(step.Kind));
        return Context.SignInAsync(
            SchemeOf(step.Kind),
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IssuedUtc = clock.GetUtcNow(), ExpiresUtc = step.ExpiresAt });
    }

    public async Task<PendingStep?> ReadAsync(string scheme)
    {
        var result = await Context.AuthenticateAsync(scheme);
        return result.Principal?.FindFirstValue(StepClaim) is { } json
            ? JsonSerializer.Deserialize<PendingStep>(json)
            : null;
    }

    /// <summary>Başka hesabın oturumunda başlamış değişiklik yok sayılır.</summary>
    public async Task<PendingStep?> ReadChangeAsync(string? userId)
    {
        var step = await ReadAsync(ChangeScheme);
        return step?.UserId.ToString(CultureInfo.InvariantCulture) == userId ? step : null;
    }

    /// <summary>Tamamlanamayan güvenlik değişikliğini bırakır.</summary>
    /// <returns>Başlamış bir değişiklik yoksa false; süresi dolmuş olan da başlamış sayılır.</returns>
    public async Task<bool> AbandonChangeAsync()
    {
        if (!Context.Request.Cookies.ContainsKey(ChangeCookie))
        {
            return false;
        }

        await ClearAsync(ChangeScheme);
        return true;
    }

    public Task ClearAsync(string scheme) => Context.SignOutAsync(scheme);

    public static string SchemeOf(PendingKind kind) =>
        kind is PendingKind.LoginCode or PendingKind.LoginSetup ? LoginScheme : ChangeScheme;

    /// <summary>Yarım girişin ait olduğu sayfa; başka adım sayfası açılırsa buraya dönülür.</summary>
    public static string LoginPageOf(PendingStep? step) => step switch
    {
        { Kind: PendingKind.LoginCode } => CodePath,
        { Kind: PendingKind.LoginSetup, VerifiedStep: null } => SetupPath,
        { Kind: PendingKind.LoginSetup } => SetupCodesPath,
        _ => ExpiredLoginPath,
    };

    /// <summary>Güvenlik değişikliğinin ait olduğu sayfa; değişiklik yoksa güvenlik sayfası.</summary>
    public static string ChangePageOf(PendingStep? step) => step switch
    {
        { Kind: PendingKind.NewPhone, VerifiedStep: null } => NewPhonePath,
        { Kind: PendingKind.NewPhone or PendingKind.NewRecoveryCodes } => NewCodesPath,
        _ => SecurityPath,
    };
}
