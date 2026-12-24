using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PubLedger.Web.Shared.Data;

namespace PubLedger.Web.Shared.Identity;

public enum PasswordOutcome
{
    /// <summary>Nedeni bilerek ayırt edilmez: hesap yok, parola hatalı veya hesap kilitli.</summary>
    Rejected,
    SignedIn,
    CodeRequired,
    SetupRequired,
}

/// <summary>
/// Girişin parola adımı ve kilit (docs/security.md). Identity'nin hazır kilidi yerine burada: süre
/// TimeProvider'dan okunur ve sayaç satır kilidi altında artar, böylece aynı anda gönderilen denemeler
/// 5 hak sınırını aşamaz.
/// </summary>
public sealed class SignInService(
    AppDbContext db,
    SignInManager<AppUser> signIn,
    PendingSteps pending,
    IPasswordHasher<AppUser> hasher,
    ILookupNormalizer normalizer,
    TimeProvider clock)
{
    private static readonly AppUser _nobody = new();
    private static string? _nobodyHash;

    /// <summary>Müdür'de oturumu açar; Sahip'te yalnız ikinci adımı başlatır.</summary>
    public async Task<PasswordOutcome> SignInAsync(string userName, string password, string returnUrl)
    {
        var (user, isOwner) = await VerifyAsync(normalizer.NormalizeName(userName), password);
        if (user is null)
        {
            return PasswordOutcome.Rejected;
        }

        if (!isOwner)
        {
            await signIn.SignInAsync(user, isPersistent: false);
            return PasswordOutcome.SignedIn;
        }

        var kind = user.ProtectedTotpKey is null ? PendingKind.LoginSetup : PendingKind.LoginCode;
        await pending.StartAsync(kind, user, returnUrl);
        return kind == PendingKind.LoginSetup ? PasswordOutcome.SetupRequired : PasswordOutcome.CodeRequired;
    }

    /// <summary>Kilidi kaldırır, açık oturumları ve yarım girişleri düşürür; ikinci adıma dokunmaz.</summary>
    /// <returns>Hesap yoksa false.</returns>
    public async Task<bool> ResetPasswordAsync(string userName, string password)
    {
        var hash = hasher.HashPassword(_nobody, password);
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (await db.LockUserAsync(normalizer.NormalizeName(userName)) is not { } user)
        {
            return false;
        }

        user.PasswordHash = hash;
        user.ClearFailures();
        user.EndSessions();
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

    private async Task<(AppUser? User, bool IsOwner)> VerifyAsync(string normalizedName, string password)
    {
        // Pahalı parola doğrulaması kilit ve açık transaction dışında, hesap olsun olmasın bir kez yapılır:
        // paralel istekler sıraya girip hesabın varlığını süreden ele vermez.
        var candidate = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(user => user.NormalizedUserName == normalizedName);
        _nobodyHash ??= hasher.HashPassword(_nobody, Guid.NewGuid().ToString());
        var hash = candidate?.PasswordHash ?? _nobodyHash;
        var verification = hasher.VerifyHashedPassword(candidate ?? _nobody, hash, password);
        var isValid = verification != PasswordVerificationResult.Failed;
        var renewedHash = verification == PasswordVerificationResult.SuccessRehashNeeded
            ? hasher.HashPassword(_nobody, password)
            : null;

        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = await db.LockUserAsync(normalizedName);
        var now = clock.GetUtcNow();
        if (user is null || user.IsLockedAt(now))
        {
            return (null, false);
        }

        // Doğrulama sırasında parola değiştiyse eski parola geçersizdir.
        isValid = isValid && user.PasswordHash == hash;
        var isOwner = await db.IsOwnerAsync(user.Id);
        if (!isValid)
        {
            user.RegisterFailure(now);
        }
        else if (!isOwner)
        {
            // Sahip'in sayacı ancak ikinci adım da bitince sıfırlanır: yoksa parolayı bilen biri,
            // parolayı yeniden girerek sınırsız kod deneyebilir.
            user.ClearFailures();
        }

        if (isValid && renewedHash is not null)
        {
            // Parola aynı, yalnız saklama ayarı yeni: damga değişmez, açık oturumlar düşmez.
            user.PasswordHash = renewedHash;
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return (isValid ? user : null, isOwner);
    }
}
