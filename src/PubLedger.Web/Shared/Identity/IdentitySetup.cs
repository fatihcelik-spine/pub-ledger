using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using PubLedger.Web.Shared.Data;

namespace PubLedger.Web.Shared.Identity;

/// <summary>Kimlik kuralları (docs/security.md, AuthN / AuthZ) tek yerde.</summary>
public static class IdentitySetup
{
    public const int MinPasswordLength = 12;
    public const int MaxPasswordLength = 128;
    public const string LoginPath = "/giris";
    public const string ReturnUrlParameter = "donus";
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromHours(12);
    public const string AllowedUserNameCharacters =
        "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789._-";

    public static IServiceCollection AddPubLedgerIdentity(this IServiceCollection services)
    {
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
                options.Lockout.MaxFailedAccessAttempts = SignInService.MaxFailedAttempts;
                options.Lockout.DefaultLockoutTimeSpan = SignInService.LockoutDuration;
            })
            .AddEntityFrameworkStores<AppDbContext>();
        services.AddScoped<SignInService>();

        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "publedger";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.LoginPath = LoginPath;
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

        // Varsayılan ret: açıkça anonim işaretlenmeyen her şey giriş ister.
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        return services;
    }
}
