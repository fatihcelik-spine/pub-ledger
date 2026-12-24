using Microsoft.AspNetCore.Identity;

namespace PubLedger.Web.Shared.Data;

/// <summary>
/// Kilit, sayaç, ikinci adım ve parola alanları yalnız <see cref="AppDbContext.LockUserAsync(long)"/>
/// ile kilitlenip taze okunan satırda değiştirilir.
/// </summary>
public class AppUser : IdentityUser<long>
{
    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    /// <summary>Ekranda görünen ad; kullanıcı adından bağımsız ve serbesttir.</summary>
    public string DisplayName { get; set; } = "";

    /// <summary>Doğrulama uygulamasının anahtarı, anahtarlıkla şifreli. Null: ikinci adım kurulu değil.</summary>
    public string? ProtectedTotpKey { get; set; }

    /// <summary>Son kabul edilen kodun adımı; o ve daha eski kodlar bir daha geçmez.</summary>
    public long? LastTotpStep { get; set; }

    /// <summary>Kullanılmamış kurtarma kodlarının özetleri.</summary>
    public string[] RecoveryCodeHashes { get; set; } = [];

    public bool IsLockedAt(DateTimeOffset now) => LockoutEnd > now;

    /// <summary>Hatalı parola, doğrulama kodu ve kurtarma kodu aynı sayacı artırır.</summary>
    public void RegisterFailure(DateTimeOffset now)
    {
        if (++AccessFailedCount >= MaxFailedAttempts)
        {
            AccessFailedCount = 0;
            LockoutEnd = now + LockoutDuration;
        }
    }

    public void ClearFailures()
    {
        AccessFailedCount = 0;
        LockoutEnd = null;
    }

    /// <summary>Açık oturumlar ve yarım kalan işlemler bu damgaya bağlıdır; değişince düşerler.</summary>
    public void EndSessions() => SecurityStamp = Guid.NewGuid().ToString();
}
