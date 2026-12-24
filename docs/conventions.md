# Conventions

> Yalnız gerçek kurallar: her kural ya araçla zorlanır (tercih edilen) ya da review'da denetlenir.

## Language
- Chat language (interviews, sessions): Türkçe (`tr`)
- Document language (docs/, specs, plans, ADRs, review and verify reports): Türkçe (`tr`)
- Always English (protocol, not prose): ANEW core files, template headings and field labels,
  `Status:` values (Draft / Approved / In progress / Shipped), `Approved by / on:`, `Source:`.
- Code identifiers, branch names: English. Commit messages: Conventional Commits tipi ve kapsamı
  İngilizce, açıklama Türkçe — `feat(cash-register): gün sonu kasa farkı hesabı [plan 0002/3]`.
  Arayüz metinleri Türkçe. Türkçe terim ↔ kod adı sözlüğü: `docs/domain.md`, Ubiquitous language.
- Agent messages (handoff summaries, refusals, `Next:` lines): chat language; command names, file
  paths and protocol fields verbatim.

## Language & framework versions
Bootstrap'ta (2026-12-17) seçildi; tam sürümler walking skeleton'da resmi kaynaktan doğrulanıp
`global.json` ve paket sürümleriyle sabitlenir.
- .NET 10 SDK (LTS), C# varsayılan dil sürümü; `global.json` ile SDK sabit.
- ASP.NET Core 10 Razor Pages + HTMX (yerel dosya olarak, CDN değil).
- PostgreSQL 17; EF Core 10 + Npgsql EF Core sağlayıcısı; EFCore.NamingConventions (snake_case).
- ASP.NET Core Identity; ClosedXML; xUnit, Testcontainers.PostgreSql, AngleSharp, ArchUnitNET (`TngTech.ArchUnitNET`).
- Paket sürümleri merkezi: `Directory.Packages.props`.

## Naming
- C# standart: tipler/metotlar `PascalCase`, yerel değişken/parametre `camelCase`, özel alan `_camelCase`.
- Modül = klasör = ad alanı: `PubLedger.Core.CashRegister`, `PubLedger.Web.CashRegister.Pages`.
- Veritabanı: `snake_case` tablo ve kolonlar (EFCore.NamingConventions).
- Testler: `<Metot/Senaryo>_<Durum>_<Beklenen>`; iş kuralı testinin adı veya `[Trait("BR","BR-7")]` kuralı anar.
- Branch'ler: `docs/git.md`.

## Error handling
- Beklenen hatalar (geçersiz giriş, kapalı güne yazma, eşzamanlılık çakışması) `Result`/`Result<T>`
  olarak döner ve formda alan bazında gösterilir; akış kontrolü için exception kullanılmaz.
- Beklenmeyen hatalar loglanır; kullanıcı genel hata sayfası görür. Canlıda stack trace, SQL ve
  iç tip adı sızmaz.
- Boş `catch` ve hatayı yutmak yasak.
- Excel içe aktarma ya hep ya hiç: tek transaction, satır bazında hata listesi (BR-2).

## Data rules
- **Para:** `Money` (`readonly record struct`, `long` kuruş). Veritabanında `bigint`. `float`/`double`
  yasak; oran hesapları `decimal` ile yapılır ve sonuçta açıkça yuvarlanır (`MidpointRounding.AwayFromZero`).
- **Zaman:** zaman damgaları UTC (`timestamptz`, `DateTimeOffset`); gösterim `Europe/Istanbul`.
  Saat yalnız `TimeProvider`'dan alınır. İş günü `DateOnly`; tek fonksiyonda, İstanbul saatinde 06:00 sınırıyla.
- **Kültür:** arayüz `tr-TR` (`1.234,56 ₺`, `0,3 şişe`); form ve Excel'den gelen sayılar açık kültürle
  okunur — sunucu varsayılan kültürüne güvenilmez.
- **Bütünlük:** para hareketi yapan her işlem tek transaction. Fiziksel silme yok; düzeltme Sahip
  düzeltmesi + değişiklik izi (BR-20). Gün sonu ve sayım `xmin` eşzamanlılık belirteci taşır.
- **Kimlikler:** tablo birincil anahtarları `long` identity; dışarı açılan URL'lerde de aynı (iki kullanıcılı iç uygulama).

## Known traps
- `DateTime.Now`/`UtcNow` — Npgsql `timestamptz` yalnız `Kind=Utc` kabul eder, çalışma anında patlar — her zaman `TimeProvider` + `DateTimeOffset` — from bootstrap 2026-12-17
- Excel sayıları `double` gelir (19,99 → 1998 kuruş) — önce `decimal`'e, sonra `AwayFromZero` ile kuruşa; dönüşüm tek fonksiyonda — from bootstrap 2026-12-17
- Türkçe büyük/küçük harf (`"i".ToUpper()` kültüre bağlı) — kullanıcının yazdığı adlar (stok kalemi, ürün eşleştirme) yalnız `Core/Shared/Names` ile temizlenir (`Clean`: uç boşlukları atar, aradakileri teke indirir, NFC; kontrol karakterleri, U+200B, U+FEFF ve U+FFFE de ayırıcıdır) ve karşılaştırılır (`Key`: `Clean` + `tr-TR` büyük harf); diğer karşılaştırmalar `StringComparison.Ordinal` — from bootstrap 2026-12-17
- `long / long` tam sayıya keser, marj/kaçak yüzdesi sessizce 0 olur — oranlar `decimal` ile — from bootstrap 2026-12-17
- HTMX POST'ları antiforgery token'ını başlıkta göndermezse 400 döner — token başlığı tek yerde, layout'ta ayarlanır — from bootstrap 2026-12-17
- EF Core: eşzamanlılık belirteci Postgres'te `xmin`; lazy loading açık kalırsa raporlarda N+1 — lazy loading kapalı, ihtiyaç olan ilişki `Include`/projeksiyonla — from bootstrap 2026-12-17
- `<form action="…">` elle yazılırsa Razor antiforgery token'ı eklemez, gönderim 400 döner — `asp-page` kullan — from spec 0001
- Her istekte yenilenen kayan oturum `IssuedUtc`'yi sıfırlar, `SecurityStampValidator` hiç çalışmaz — `ValidationInterval` sıfır yapılır — from spec 0001
- `FOR UPDATE` sorgusu, aynı `DbContext`'te izlenen varlığı eski değerleriyle döndürür (oturum doğrulaması hesabı önceden yükler) — kilitlemeden önce `ChangeTracker.Clear()`; hesap için `AppDbContext.LockUserAsync` — from spec 0002
- Testcontainers Docker ister — Docker yoksa tam profil kırmızıdır; `check.conf` `requires` satırı bunu en başta söyler — from bootstrap 2026-12-17

## Enforced by tooling
Hepsi `scripts/check`'in adımlarıdır (`scripts/check.conf`).
- Derleyici: `Nullable` açık, `TreatWarningsAsErrors`, .NET analizörleri (`AnalysisLevel` latest-recommended).
- Biçim: `dotnet format --verify-no-changes` + `.editorconfig`.
- Mimari: yasak bağımlılık 1–3 (`docs/architecture.md`) — ArchUnitNET.
- Bağımlılık açıkları: `dotnet list package --vulnerable --include-transitive` (High/Critical → kırmızı).
- Review'da denetlenen (araç yok): yasak bağımlılık 4 (sayfada para hesabı), `Html.Raw` yasağı, boş `catch`.
