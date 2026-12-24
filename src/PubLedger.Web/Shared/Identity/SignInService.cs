using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PubLedger.Web.Shared.Data;

namespace PubLedger.Web.Shared.Identity;

/// <summary>
/// Kullanıcı adı + parola girişi ve kilit (docs/security.md). Identity'nin hazır kilidi yerine burada:
/// süre TimeProvider'dan okunur ve sayaç satır kilidi altında artar, böylece aynı anda gönderilen
/// denemeler 5 hak sınırını aşamaz.
/// </summary>
public sealed class SignInService(
    AppDbContext db,
    UserManager<AppUser> users,
    SignInManager<AppUser> signIn,
    IPasswordHasher<AppUser> hasher,
    ILookupNormalizer normalizer,
    TimeProvider clock)
{
    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private static readonly AppUser _nobody = new();
    private static string? _nobodyHash;

    /// <returns>Giriş yapıldıysa true. Başarısızlığın nedeni bilerek dönülmez.</returns>
    public async Task<bool> SignInAsync(string userName, string password)
    {
        var user = await VerifyAsync(normalizer.NormalizeName(userName), password);
        if (user is null)
        {
            return false;
        }

        await signIn.SignInAsync(user, isPersistent: false);
        return true;
    }

    private async Task<AppUser?> VerifyAsync(string normalizedName, string password)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = await db.Users
            .FromSql($"SELECT * FROM users WHERE normalized_user_name = {normalizedName} FOR UPDATE")
            .SingleOrDefaultAsync();
        var now = clock.GetUtcNow();
        if (user is null || user.LockoutEnd > now)
        {
            // Yanıt süresi hesabın yokluğunu veya kilidini ele vermesin.
            _nobodyHash ??= hasher.HashPassword(_nobody, Guid.NewGuid().ToString());
            hasher.VerifyHashedPassword(_nobody, _nobodyHash, password);
            return null;
        }

        var isValid = await users.CheckPasswordAsync(user, password);
        if (isValid)
        {
            user.AccessFailedCount = 0;
            user.LockoutEnd = null;
        }
        else if (++user.AccessFailedCount >= MaxFailedAttempts)
        {
            user.AccessFailedCount = 0;
            user.LockoutEnd = now + LockoutDuration;
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return isValid ? user : null;
    }
}
