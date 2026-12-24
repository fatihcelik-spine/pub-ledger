using System.Globalization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Net.Codecrete.QrCodeGenerator;
using PubLedger.Core.Shared;
using PubLedger.Web.Shared.Data;

namespace PubLedger.Web.Shared.Identity;

public enum StepOutcome
{
    Accepted,

    /// <summary>Kod hatalı, kullanılmış veya hesap kilitli; hangisi olduğu ayırt edilmez.</summary>
    Rejected,

    /// <summary>Hesap bu arada değişti; işlem baştan başlamalı.</summary>
    Expired,
}

/// <summary>Kurulum ekranında gösterilen anahtar: karekodun SVG yolu ve elle girilecek yazımı.</summary>
public sealed record AuthenticatorKey(string Text, string QrPath, int QrSize);

/// <summary>
/// Sahip'in ikinci adımı (docs/security.md). Her karar, kilitlenip taze okunan hesap satırında verilir:
/// aynı anda gelen istekler bir kodu iki kez kullanamaz ve 5 hak sınırını aşamaz.
/// </summary>
public sealed class TwoFactorService(
    AppDbContext db,
    SignInManager<AppUser> signIn,
    PendingSteps pending,
    IPasswordHasher<AppUser> hasher,
    IDataProtectionProvider protection,
    TimeProvider clock)
{
    private const string Issuer = "pub-ledger";
    private const int QrBorder = 4;

    public Task<StepOutcome> CompleteLoginWithCodeAsync(PendingStep step, string code) =>
        CompleteLoginAsync(step, user => TryUseTotp(user, code));

    public Task<StepOutcome> CompleteLoginWithRecoveryCodeAsync(PendingStep step, string code) =>
        CompleteLoginAsync(step, user => TryUseRecoveryCode(user, code));

    /// <summary>
    /// Güvenlik değişikliğini başlatır: parola ile birlikte doğrulama kodu ya da kurtarma kodu ister.
    /// Parola hatalıysa kod harcanmaz.
    /// </summary>
    public async Task<StepOutcome> BeginChangeAsync(long userId, PendingKind kind, string password, string code)
    {
        // Pahalı parola doğrulaması satır kilidinin dışında yapılır; özet kilit altında yeniden karşılaştırılır.
        var candidate = await db.Users.AsNoTracking().SingleAsync(user => user.Id == userId);
        var isValid = hasher.VerifyHashedPassword(candidate, candidate.PasswordHash!, password)
            != PasswordVerificationResult.Failed;
        var (outcome, user) = await DecideAsync(kind, userId, candidate.SecurityStamp!, user =>
            isValid && user.PasswordHash == candidate.PasswordHash
                && (TryUseTotp(user, code) || TryUseRecoveryCode(user, code)));
        if (outcome == StepOutcome.Accepted)
        {
            await pending.StartAsync(kind, user!, PendingSteps.SecurityPath);
        }

        return outcome;
    }

    /// <summary>Yeni telefonun ilk kodu. Doğruysa kurtarma kodları üretilir; hesapta henüz bir şey değişmez.</summary>
    public async Task<StepOutcome> VerifyNewKeyAsync(PendingStep step, string code)
    {
        if (step is not { NewKey: { } key, VerifiedStep: null })
        {
            return StepOutcome.Expired;
        }

        long? verified = null;
        var (outcome, _) = await DecideAsync(step, user =>
        {
            verified = Totp.FindStep(key, code, clock.GetUtcNow(), lastAccepted: null);
            return verified is not null;
        });
        if (outcome == StepOutcome.Accepted)
        {
            await pending.SaveAsync(step with { VerifiedStep = verified, NewRecoveryCodes = RecoveryCodes.NewSet() });
        }

        return outcome;
    }

    /// <summary>"Kodları kaydettim": yeni anahtar ve kodlar ancak burada geçerli olur, eskileri düşer.</summary>
    public async Task<StepOutcome> ConfirmAsync(PendingStep step)
    {
        if (step.NewRecoveryCodes.Length == 0 || (step.NewKey is not null && step.VerifiedStep is null))
        {
            return StepOutcome.Expired;
        }

        var (outcome, user) = await DecideAsync(step, user =>
        {
            if (step.NewKey is not null)
            {
                user.ProtectedTotpKey = Protector(user).Protect(Convert.ToBase64String(step.NewKey));
                user.LastTotpStep = step.VerifiedStep;
            }

            user.RecoveryCodeHashes = [.. step.NewRecoveryCodes.Select(RecoveryCodes.Hash)];
            user.EndSessions();
            if (step.Kind == PendingKind.LoginSetup)
            {
                user.ClearFailures();
            }

            return true;
        });
        return await FinishAsync(step, outcome, user);
    }

    /// <summary>
    /// Telefonu ve kurtarma kodlarını siler, açık oturumları düşürür; sonraki giriş yeni kurulum ister.
    /// Parola ve kilit değişmez. Anahtarlık gerekmez: anahtarlık kaybolduğunda da çalışır.
    /// </summary>
    /// <returns>İkinci adım kurulu değilse false.</returns>
    public async Task<bool> ResetAsync(long userId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (await db.LockUserAsync(userId) is not { ProtectedTotpKey: not null } user)
        {
            return false;
        }

        user.ProtectedTotpKey = null;
        user.LastTotpStep = null;
        user.RecoveryCodeHashes = [];
        user.EndSessions();
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

    public async Task<AuthenticatorKey> DescribeAsync(PendingStep step)
    {
        var user = await db.Users.FindAsync(step.UserId);
        var secret = Totp.ToBase32(step.NewKey);
        var account = Uri.EscapeDataString($"{Issuer}:{user?.UserName}");
        var qr = QrCode.EncodeText($"otpauth://totp/{account}?secret={secret}&issuer={Issuer}", QrCode.Ecc.Medium);
        return new AuthenticatorKey(
            string.Join(' ', secret.Chunk(4).Select(group => new string(group))),
            qr.ToGraphicsPath(QrBorder),
            qr.Size + (2 * QrBorder));
    }

    private async Task<StepOutcome> CompleteLoginAsync(PendingStep step, Func<AppUser, bool> tryUse)
    {
        if (step.Kind != PendingKind.LoginCode)
        {
            return StepOutcome.Expired;
        }

        var (outcome, user) = await DecideAsync(step, user =>
        {
            if (!tryUse(user))
            {
                return false;
            }

            user.ClearFailures();
            return true;
        });
        return await FinishAsync(step, outcome, user);
    }

    private async Task<StepOutcome> FinishAsync(PendingStep step, StepOutcome outcome, AppUser? user)
    {
        if (outcome == StepOutcome.Accepted)
        {
            await pending.ClearAsync(PendingSteps.SchemeOf(step.Kind));
            await signIn.SignInAsync(user!, isPersistent: false);
        }

        return outcome;
    }

    private Task<(StepOutcome Outcome, AppUser? User)> DecideAsync(PendingStep step, Func<AppUser, bool> accept) =>
        DecideAsync(step.Kind, step.UserId, step.SecurityStamp, accept);

    /// <param name="accept">Satır kilidi altında çalışır; false dönerse deneme hatalı sayılır.</param>
    private async Task<(StepOutcome Outcome, AppUser? User)> DecideAsync(
        PendingKind kind, long userId, string securityStamp, Func<AppUser, bool> accept)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = await db.LockUserAsync(userId);

        // Kurulum yalnız ikinci adımı olmayan hesapta, diğer işlemler yalnız olanda sürer: parolayı bilen
        // biri kurulum sayfasından ikinci adımı atlayamaz.
        var needsSetup = kind == PendingKind.LoginSetup;
        if (user is null || user.SecurityStamp != securityStamp || needsSetup != (user.ProtectedTotpKey is null))
        {
            return (StepOutcome.Expired, null);
        }

        var now = clock.GetUtcNow();
        if (user.IsLockedAt(now))
        {
            return (StepOutcome.Rejected, null);
        }

        var accepted = accept(user);
        if (!accepted)
        {
            user.RegisterFailure(now);
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return (accepted ? StepOutcome.Accepted : StepOutcome.Rejected, user);
    }

    private bool TryUseTotp(AppUser user, string code)
    {
        var key = Convert.FromBase64String(Protector(user).Unprotect(user.ProtectedTotpKey!));
        if (Totp.FindStep(key, code, clock.GetUtcNow(), user.LastTotpStep) is not { } step)
        {
            return false;
        }

        user.LastTotpStep = step;
        return true;
    }

    private static bool TryUseRecoveryCode(AppUser user, string code)
    {
        var hash = RecoveryCodes.Hash(code);
        if (!user.RecoveryCodeHashes.Contains(hash))
        {
            return false;
        }

        user.RecoveryCodeHashes = [.. user.RecoveryCodeHashes.Where(other => other != hash)];
        return true;
    }

    /// <summary>Hesaba bağlı amaç: bir hesabın şifreli anahtarı başka hesabın satırına taşınamaz.</summary>
    private IDataProtector Protector(AppUser user) => protection.CreateProtector(
        "PubLedger.TwoFactor", user.Id.ToString(CultureInfo.InvariantCulture));
}
