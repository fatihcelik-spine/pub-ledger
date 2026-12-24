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
    SignInManager<AppUser> signIn,
    IPasswordHasher<AppUser> hasher,
    ILookupNormalizer normalizer,
    TimeProvider clock)
{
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
        // Pahalı parola doğrulaması kilit ve açık transaction dışında, hesap olsun olmasın bir kez yapılır:
        // paralel istekler sıraya girip hesabın varlığını süreden ele vermez.
        var candidate = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(user => user.NormalizedUserName == normalizedName);
        _nobodyHash ??= hasher.HashPassword(_nobody, Guid.NewGuid().ToString());
        var hash = candidate?.PasswordHash ?? _nobodyHash;
        var isValid = hasher.VerifyHashedPassword(candidate ?? _nobody, hash, password)
            != PasswordVerificationResult.Failed;

        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = await db.LockUserAsync(normalizedName);
        var now = clock.GetUtcNow();
        if (user is null || user.IsLockedAt(now))
        {
            return null;
        }

        // Doğrulama sırasında parola değiştiyse eski parola geçersizdir.
        isValid = isValid && user.PasswordHash == hash;
        if (isValid)
        {
            user.ClearFailures();
        }
        else
        {
            user.RegisterFailure(now);
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return isValid ? user : null;
    }
}
