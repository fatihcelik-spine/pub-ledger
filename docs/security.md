# Security

> Her plan ve review'da uyulması gereken taban kurallar. Bootstrap'ta (2026-12-17) dolduruldu.

## Secrets
- Secrets never enter the repo, specs, prompts, or chat. `.env` is gitignored; provide `.env.example`.
- Agents never print secret values, even when debugging.
- Geliştirmede `dotnet user-secrets`, canlıda ortam değişkenleri (bağlantı dizesi).
- Gerçek satış Excel'leri ve gerçek veri dökümleri repoya girmez; testler sentetik veri kullanır.

## Input & output
- **Excel yükleme:** yalnız `.xlsx` (uzantı + içerik imzası), en fazla 5 MB ve 5.000 satır; formüller
  hesaplanmaz, yalnız hücre değerleri okunur; doğrulama hatası satır bazında döner (BR-2).
- **Form girdisi:** sunucu tarafında doğrulanır (istemci doğrulaması yalnız kolaylık); sayılar açık kültürle okunur.
- **Çıktı:** Razor varsayılan HTML kodlaması; `Html.Raw` yasak.
- **Hata mesajları:** canlıda stack trace, SQL, bağlantı bilgisi veya iç tip adı gösterilmez.
- **CSRF:** Razor Pages antiforgery açık; HTMX istekleri token'ı başlıkta gönderir.

## AuthN / AuthZ
- **AuthN:** ASP.NET Core Identity. Dışarıdan kayıt yok — kayıt sayfası kaldırılır; hesaplar Sahip'in
  çalıştırdığı bir komut satırı komutuyla açılır. Parola 12–128 karakter (tür zorunluluğu yok); 5 hatalı denemede 15 dk kilit.
  **Sahip hesabında TOTP iki adımlı doğrulama zorunlu ve kapatılamaz** (spec 0002): paroladan sonra 6 haneli
  kod ya da tek kullanımlık kurtarma kodu. Hatalı parola ve kodlar aynı kilit sayacını artırır; Sahip'in
  sayacı yalnız giriş tamamlanınca sıfırlanır. Yarım giriş oturum değildir, 10 dakikada biter. Oturum çerezi `Secure`, `HttpOnly`,
  `SameSite=Lax`; 12 saat hareketsizlikte düşer.
- **Roller:** `Sahip`, `Müdür`. Başka rol yok.
- **Varsayılan reddet:** global fallback policy = giriş yapmış kullanıcı; anonim erişim yalnız giriş sayfası,
  statik dosyalar ve hata işlenirken gösterilen hata sayfası.
- **Anahtarlık:** TOTP anahtarı ve çerezler ASP.NET Core Data Protection ile korunur. Anahtarlık dizini
  (`KeyRing:Path`) veritabanında ve veritabanı yedeğinde **durmaz**; yalnız uygulama kullanıcısı okuyabilir,
  ayrı yedeklenir. Geliştirme dışında bu dizin yoksa sunucu açılmaz. Kurtarma kodlarının yalnız özeti saklanır.
- **Hesap satırı:** parola, sayaç, kilit ve ikinci adım yalnız `AppDbContext.LockUserAsync` ile kilitlenip
  taze okunan satırda değişir; parola veya ikinci adım değişince güvenlik damgası da yenilenir.
- **`SahipOnly` politikası:** Güvenlik sayfalarına (`Shared/Pages/Security*`) uygulanır; `Profitability` klasörünün tüm sayfalarına klasör bazında uygulanır;
  kâr/marj/sabit gider verisi döndüren sorgu servisleri de rolü ayrıca denetler (BR-19). Menüden
  gizlemek yetki sayılmaz. Sahip düzeltmesi (BR-20) de `SahipOnly`'dir.
- **Taşıma:** yalnız HTTPS; HSTS açık.
- **Kişisel veri (KVKK):** yalnız kullanıcı hesapları (kişi başına bir hesap) ve tedarikçi firma bilgisi; müşteri verisi yok.

## Dependencies
- Yeni NuGet paketi yalnız plan onayında, gerekçesiyle eklenir (plan dosyasında yazılı).
- Lisans: MIT, Apache-2.0, BSD veya PostgreSQL. Ticari, GPL/AGPL veya "ücretsiz ama ticari kullanımda lisanslı"
  (ör. EPPlus v5+) paket eklenmez.
- Paketin aktif bakımı olmalı (son 12 ayda sürüm); terk edilmiş paket eklenmez.
- `dotnet list package --vulnerable --include-transitive` bir check adımıdır; High/Critical açık
  check'i kırmızıya düşürür.
- Ön yüz kütüphaneleri (HTMX) yerel dosya olarak sunulur, CDN'den yüklenmez.

## Review lens
Security is a mandatory dimension of every independent review (see `prompts/review.md`), not a
separate afterthought phase.
