# Backlog — deferred findings

Findings triaged as **defer**: real, but fixed later by decision (`workflows/feature-development.md`,
step 7) — a human's, or `auto` by the Approvals rule (a Low/Info finding still reported after
fix-2 lands here with `Deferred by: auto`). Nothing lands here without that decision; noise is rejected in the triage record, not parked here.

- A criterion moved out at the ship gate (R-08, `→ moved to B-<n>`) lands here too, by the
  human's ship decision; the entry names the spec and criterion.
- One entry per finding, newest last. Delete the entry in the commit of the work that closes it.
- An entry that grows into new behavior becomes a spec (`specs/active/`), not a fix.

<!-- Format (labels stay English):
- **B-<n>** — <finding, one line> — Source: spec <NNNN>, review round <n> (<file:line>) — Severity: <…>
  — Recommendation: <the reviewer's action> — Deferred by: <name, or auto>, <YYYY-MM-DD>, <why>
  A decision deferred at bootstrap (its REPORT) uses Source: bootstrap <YYYY-MM-DD>.
-->

- **B-1** — Barındırma ve yedekleme kararı verilmedi (uygulama sunucusu, yönetilen PostgreSQL, günlük yedek, bölge) — Source: bootstrap 2026-12-17 — Severity: Medium
  — Recommendation: Faz 1'in ilk ship'inden önce karar verilsin; günlük yedekli yönetilen PostgreSQL + AB/TR bölgesinde küçük bir container sunucusu; HTTPS ve HSTS `docs/security.md`'ye göre; anahtarlık dizini (`KeyRing:Path`, spec 0002) kalıcı diskte ve veritabanı yedeğinden ayrı yedeklensin — Deferred by: fatihcelik-spine, 2026-12-17, walking skeleton ve ilk özellikler canlı ortam gerektirmiyor
- **B-2** — 400 (eskimiş koruma belirteci) ve 404 yanıtları kullanıcıya boş sayfa gösteriyor — Source: spec 0001, review round 1 (src/PubLedger.Web/Program.cs:37) — Severity: Low
  — Recommendation: kısa Türkçe bir durum sayfası (`UseStatusCodePagesWithReExecute`); metni önce spec'te tanımlansın — Deferred by: fatihcelik-spine, 2026-12-24, yeni bir arayüz durumu, 0001'de metni yok
- **B-5** — Açık verisi sunmayan bir NuGet kaynağında `vulnerable` ve `build` adımları açık paketle de yeşil kalıyor — Source: spec 0001, VERIFY round 1 (scripts/check.conf, vulnerable) — Severity: Low
  — Recommendation: repoya `<clear />` + nuget.org içeren `nuget.config` eklensin — Deferred by: fatihcelik-spine, 2026-12-24, yalnız kaynak ayarı farklı bir makinede oluşur
- **B-6** — Çerez testi `CookieSecurePolicy.Always` ile `SameAsRequest`'i ayırt etmiyor — Source: spec 0001, VERIFY round 1 (tests/PubLedger.Web.Tests/SessionTests.cs) — Severity: Info
  — Recommendation: ayar `Always` olarak ya da HTTP istekle doğrulansın; B-1 ile birlikte — Deferred by: fatihcelik-spine, 2026-12-24, TLS'i önündeki sunucunun sonlandırdığı barındırmada önem kazanır
- **B-7** — `RecoveryNotice_WhenHomeWasNotOpened_IsNotShownInTheNextLogin` testi, düzeltme geri alınsa da yeşil kalıyor: `IsLoggedInAsync()` ana sayfayı açıp mesajı denetimden önce tüketiyor — Source: spec 0002, review round 2 (tests/PubLedger.Web.Tests/TwoFactorLoginTests.cs) — Severity: Low
  — Recommendation: `IsLoggedInAsync()` satırı kalksın; ana sayfa bir kez açılıp hem `#display-name`'in varlığı hem `#recovery-notice`'in yokluğu doğrulansın — Deferred by: fatihcelik-spine, 2026-12-24, düzeltmenin kendisi çalışıyor; sonra yapılacak
- **B-8** — "Kodları kaydettim" iki kez gönderilir, istekler yarışır ve ilk yanıt kaybolursa değişiklik kaydedildiği halde "Değişiklik tamamlanmadı" uyarısı çıkabiliyor — Source: spec 0002, review round 2 (src/PubLedger.Web/Shared/Pages/SecurityCodes.cshtml.cs, SecurityPhone.cshtml.cs) — Severity: Low
  — Recommendation: uyarı yalnız süre dolunca ve hesap kilitliyken (`Rejected`) gösterilsin, `Expired` sonucunda uyarısız güvenlik sayfasına dönülsün — Deferred by: fatihcelik-spine, 2026-12-24, çok dar bir yarış; sonra yapılacak
- **B-9** — Sunucu komutunda parola, istemle aynı anda (10 ms'den önce) gelirse terminalde görünebiliyor; yankı ancak ilk `ReadKey` ile kapanıyor — Source: spec 0002, VERIFY round 1 (src/PubLedger.Web/Shared/Cli/ConsolePasswordReader.cs) — Severity: Low
  — Recommendation: istemden önce, girdi yönlendirilmemişse `_ = Console.KeyAvailable;` (geçici kopyada denendi, sızıntı 0/6) — Deferred by: fatihcelik-spine, 2026-12-24, elle yazarken oluşmaz; dosya 0001'den geliyor
- **B-10** — U+2060, U+00AD ve U+200D gibi görünmez biçim karakterleri ad temizliğinden geçiyor; boş görünen ya da ayırt edilemeyen ad kaydedilebilir — Source: spec 0003, VERIFY round 1 (src/PubLedger.Core/Shared/Names.cs, OtherSeparators) — Severity: Low
  — Recommendation: görünmez biçim karakterleri (Unicode Cf) tek kuralla ele alınsın, U+00AD boşluğa çevrilmeyip silinsin, `NamesTests`'e durumları eklensin; Excel ad eşleştirmesiyle (BR-3) birlikte — Deferred by: auto, 2026-12-24, elle yazarken oluşmaz, hiçbir kriteri bozmaz ve kalem sonradan düzeltilebilir
