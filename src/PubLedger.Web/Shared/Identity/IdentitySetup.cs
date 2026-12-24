using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PubLedger.Core.Shared;
using PubLedger.Web.Shared.Data;

namespace PubLedger.Web.Shared.Identity;

/// <summary>Kimlik kuralları (docs/security.md, AuthN / AuthZ) tek yerde.</summary>
public static class IdentitySetup
{
    public const int MinPasswordLength = 12;
    public const int MaxPasswordLength = 128;
    public const string KeyRingPathSetting = "KeyRing:Path";
    public const string LoginPath = "/giris";
    public const string AccessDeniedPath = "/erisim-yok";
    public const string OwnerOnlyPolicy = "SahipOnly";
    public const string ReturnUrlParameter = "donus";
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromHours(12);
    public const string AllowedUserNameCharacters =
        "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789._-";

    public static IServiceCollection AddPubLedgerIdentity(
        this IServiceCollection services, IConfiguration configuration)
    {
        // Çerezleri ve doğrulama anahtarını koruyan anahtarlık. Veritabanında durmaz: yedeği ele geçiren
        // biri ikinci adımı geçemez. Ad sabittir, çalışma dizini değişse de anahtarlık aynı kalır.
        var protection = services.AddDataProtection().SetApplicationName("pub-ledger");
        if (configuration[KeyRingPathSetting] is { Length: > 0 } keyRingPath)
        {
            protection.PersistKeysToFileSystem(new DirectoryInfo(keyRingPath));
        }

        services.AddSingleton<ILookupNormalizer, UserNameNormalizer>();
        services
            .AddIdentity<AppUser, IdentityRole<long>>(options =>
            {
                options.User.AllowedUserNameCharacters = AllowedUserNameCharacters;

                // Yalnız uzunluk aranır; karakter türü zorunluluğu yoktur (spec 0001, R-3).
                options.Password.RequiredLength = MinPasswordLength;
                options.Password.RequiredUniqueChars = 1;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;

                // Girişi SignInService yürütür; Identity'nin hazır metotları kullanılırsa da kural aynı kalsın.
                options.Lockout.MaxFailedAccessAttempts = AppUser.MaxFailedAttempts;
                options.Lockout.DefaultLockoutTimeSpan = AppUser.LockoutDuration;
            })
            .AddEntityFrameworkStores<AppDbContext>();
        services.AddScoped<SignInService>();
        services.AddScoped<TwoFactorService>();
        services.AddScoped<PendingSteps>();
        services.AddAuthentication()
            .AddCookie(PendingSteps.LoginScheme, options => PendingSteps.Configure(options, "publedger-giris"))
            .AddCookie(PendingSteps.ChangeScheme, options => PendingSteps.Configure(options, PendingSteps.ChangeCookie));

        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "publedger";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.LoginPath = LoginPath;
            options.AccessDeniedPath = AccessDeniedPath;
            options.ReturnUrlParameter = ReturnUrlParameter;
            options.ExpireTimeSpan = IdleTimeout;
            options.SlidingExpiration = true;

            // Varsayılan yalnız sürenin yarısı geçince yeniler; "12 saat hareketsizlik" her istekte yenilenmeyi ister.
            options.Events.OnCheckSlidingExpiration = context =>
            {
                context.ShouldRenew = true;
                return Task.CompletedTask;
            };

            // Hata sayfası yeniden yürütülürken veritabanına gidilmez: hata zaten veritabanı olabilir.
            var validatePrincipal = options.Events.OnValidatePrincipal;
            options.Events.OnValidatePrincipal = context =>
                context.HttpContext.Features.Get<IExceptionHandlerFeature>() is null
                    ? validatePrincipal(context)
                    : Task.CompletedTask;
        });
        // Her istekte yenilenen çerez veriliş zamanını da yeniler; aralık sıfır olmazsa etkin oturumda
        // güvenlik damgası hiç denetlenmez ve parola sıfırlama açık oturumları düşürmez.
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);
        services.AddAntiforgery(options => options.Cookie.SecurePolicy = CookieSecurePolicy.Always);
        services.Configure<CookieTempDataProviderOptions>(options => options.Cookie.SecurePolicy = CookieSecurePolicy.Always);

        // Varsayılan ret: açıkça anonim işaretlenmeyen her şey giriş ister.
        services.AddAuthorizationBuilder()
            .AddPolicy(OwnerOnlyPolicy, policy => policy.RequireRole(Roles.Owner))
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        return services;
    }

    /// <summary>
    /// Kalıcı anahtarlık olmadan her yeniden kurulumda ikinci adım kaybolur; bu yüzden geliştirme dışında
    /// sunucu açılmaz. Komutlar etkilenmez: ikinci adımı sıfırlamak anahtarlık istemez.
    /// </summary>
    public static void RequireKeyRing(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment() && !Directory.Exists(app.Configuration[KeyRingPathSetting]))
        {
            throw new InvalidOperationException(
                $"Anahtarlık dizini ayarlanmamış veya yok: {KeyRingPathSetting} (docs/development.md).");
        }
    }
}
