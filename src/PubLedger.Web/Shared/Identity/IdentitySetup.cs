using Microsoft.AspNetCore.Identity;
using PubLedger.Web.Shared.Data;

namespace PubLedger.Web.Shared.Identity;

/// <summary>Kimlik kuralları (docs/security.md, AuthN / AuthZ) tek yerde.</summary>
public static class IdentitySetup
{
    public const int MinPasswordLength = 12;
    public const int MaxPasswordLength = 128;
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
            })
            .AddEntityFrameworkStores<AppDbContext>();
        return services;
    }
}
