# Spec 0001 — Walking skeleton: rollerle giriş

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0001-plan.md`
- Self-critique: done

## Intent
Sahip ve Müdür, telefondan ya da bilgisayardan kendi hesaplarıyla güvenli biçimde giriş yapabilsin;
giriş yapmayan kimse uygulamanın içini göremesin. Bu iş, sonraki özelliklerin (satış içe aktarma,
gün sonu) üzerine kurulacağı, uçtan uca çalışan en ince uygulamadır. Başarı: iki rol de giriş yapıp
kendi adını ve rolünü görür; projenin tek doğrulama komutu gerçek derleme ve testlerle yeşil olur.
Satış, kasa, stok, borç ve kâr ekranları ile canlıya alma bilinçli olarak bu işin dışındadır.

## Requirements
- **R-1** Uygulamada yalnız iki rol vardır: `Sahip` ve `Müdür`. Her hesabın tam olarak bir rolü
  olur. Hesap sayısı sınırlı değildir; her kişi kendi hesabını kullanır.
- **R-2** Hesaplar yalnız Sahip'in çalıştırdığı bir komut satırı komutuyla açılır. Komut kullanıcı
  adı, görünen ad ve rol alır; parolayı ekranda göstermeden iki kez sorar. Dışarıdan kayıt yoktur.
- **R-3** Parola 12–128 karakterdir; boşluk içerebilir, büyük harf, rakam veya sembol zorunlu değildir.
- **R-4** Giriş kullanıcı adı ve parolayla yapılır. Kullanıcı adında büyük/küçük harf fark etmez.
- **R-5** Art arda 5 hatalı denemeden sonra hesap 15 dakika kilitlenir; bu sürede doğru parola da
  kabul edilmez. Hata mesajı, hesabın var olup olmadığını veya kilitli olduğunu ele vermez.
- **R-6** Giriş sayfası (ve görünmesi için gereken dosyalar) dışında her şey giriş ister.
- **R-7** Oturum 12 saat hareketsizlikte düşer; kullanıcı istediği an çıkış yapabilir.
- **R-8** Hesap bilgileri kalıcıdır: uygulama yeniden başlatıldığında kaybolmaz.
- **R-9** Projenin doğrulama komutu derlemeyi, biçimi, birim ve entegrasyon testlerini, mimari
  yasakları ve bağımlılık açıklarını gerçekten denetler; herhangi biri bozulduğunda kırmızı olur.

## User experience
- **Flow:** Kullanıcı herhangi bir adresi açar → giriş sayfasına yönlenir → kullanıcı adı ve parola
  girer → açmak istediği sayfaya (yoksa ana sayfaya) gider → adını, rolünü ve "Çıkış" düğmesini
  görür → "Çıkış" ile giriş sayfasına döner.
- **States:**
  - Giriş, boş: iki alan ve "Giriş yap" düğmesi.
  - Giriş, eksik alan: ilgili alanın altında "Bu alan zorunludur."
  - Giriş, başarısız: "Kullanıcı adı veya parola hatalı. Art arda 5 hatalı denemede hesap 15 dakika
    kilitlenir." Kullanıcı adı alanda kalır, parola temizlenir.
  - Ana sayfa: görünen ad, rol, "Çıkış".
  - Beklenmeyen hata: "Bir sorun oluştu. Lütfen tekrar deneyin."; teknik ayrıntı yok.
  - Yükleniyor durumu yoktur (tam sayfa gönderim). Yetkisiz durumu yoktur: bu işte role özel sayfa
    yoktur, giriş yapmamış kullanıcı giriş sayfasına yönlenir.
- **Design reference:** none — the flow above is the design.
- **Accessibility:** Arayüz Türkçedir. Her alanın görünür etiketi vardır; hata mesajı alanıyla
  ilişkilidir. Akış yalnız klavyeyle tamamlanır, odak görünürdür. Metin kontrastı en az 4,5:1.
  360 px genişlikte yatay kaydırma olmaz.

## Constraints & out of scope
- Sensitive area: Kâr görünürlüğü (yetki) — rollerin ve varsayılan reddin temeli burada kurulur.
- `docs/security.md` geçerlidir: güvenli oturum çerezi, yalnız HTTPS, sahte istek (CSRF) koruması,
  sırların repoya girmemesi.
- **Canlı kullanım kısıtı:** Sahip için iki adımlı doğrulama (TOTP) spec 0002'ye bırakıldı. 0002
  tamamlanmadan uygulama canlıya alınmaz ve gerçek veri girilmez.
- Split: TOTP ve komut satırından parola sıfırlama → 0002; iskelet ile giriş tek spec'te kaldı —
  Fatih Çelik, giriş akışı iskeletin çalıştığını kanıtlayan en ince dilimdir.
- Kapsam dışı: e-posta ile parola sıfırlama, "beni hatırla", hesap yönetimi ekranı, hesap kapatma,
  yalnız Sahip'e açık sayfa ve kısıtı (ilk kâr sayfasıyla gelir), iş ekranları, barındırma ve
  yedekleme (B-1).

## Acceptance criteria
- [x] AC-1 — Komutla açılan bir `Sahip` ve bir `Müdür` hesabı doğru parolayla giriş yapar; ana sayfada her biri kendi görünen adını ve rolünü görür. Kullanıcı adının farklı büyük/küçük harfle yazılması girişi engellemez.
- [x] AC-2 — Hesap açma komutu şu durumların her birinde anlaşılır bir hata verir, başarısız çıkış koduyla biter ve hesap oluşturmaz: kullanıcı adı zaten var (harf farkı gözetmeden), rol `Sahip`/`Müdür` dışında, parola 11 veya 129 karakter, iki parola girişi farklı. 12 ve 128 karakterlik parolalar kabul edilir; parola komut çıktısında görünmez.
- [x] AC-3 — Yanlış parola, var olmayan kullanıcı adı ve kilitli hesap aynı mesajı gösterir; kullanıcı adı alanda kalır, parola alanı boşalır. Boş bırakılan alan kendi altında "Bu alan zorunludur." gösterir.
- [x] AC-4 — 5. art arda hatalı denemeden sonra doğru parola 15 dakika dolmadan reddedilir, dolduktan sonra kabul edilir. 4 hatalı denemenin ardından doğru parola kabul edilir ve sayaç sıfırlanır.
- [x] AC-5 — Giriş yapmamış kullanıcı, giriş sayfası dışındaki bir adreste içerik görmez, giriş sayfasına yönlenir ve girişten sonra istediği sayfaya döner. Uygulama dışına işaret eden dönüş adresi kullanılmaz, ana sayfa açılır. Kayıt sayfası yoktur.
- [x] AC-6 — "Çıkış"tan sonra veya 12 saat hareketsizlikten sonra ana sayfa yeniden giriş ister; 12 saat dolmadan yapılan istek oturumu uzatır. Oturum çerezi `Secure`, `HttpOnly` ve `SameSite=Lax`'tır. Koruma belirteci taşımayan giriş ve çıkış istekleri reddedilir.
- [x] AC-7 — Boş bir veritabanı tek belgelenmiş adımla kullanıma hazır olur; açılan hesap, uygulama yeniden başlatıldıktan sonra da giriş yapabilir.
- [x] AC-8 — Veritabanına ulaşılamadığında kullanıcı genel hata mesajını görür; yanıtta hata ayrıntısı, sorgu, bağlantı bilgisi veya iç tip adı yer almaz.
- [x] AC-9 — Giriş ve ana sayfa 360 px genişlikte yatay kaydırma olmadan görünür; alanların etiketleri ve hata ilişkileri vardır, akış yalnız klavyeyle tamamlanır, kontrast en az 4,5:1'dir.
- [x] AC-10 — `./scripts/check` tam profilde yeşildir ve sıfırdan fazla birim, mimari ve entegrasyon testi koşar; hızlı ve tam profil birlikte bütün testleri kapsar. Derleme hatası, biçim bozukluğu, düşen test veya `docs/architecture.md`'deki 1–3 numaralı yasak bağımlılıklardan birinin ihlali komutu kırmızıya düşürür.

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 |
| Fix rounds | 3 |
| Review findings: real / noise / deferred | 16 / 3 / 5 (inceleme + doğrulama) |
| Regressions introduced | 1 (L-8, M-1 düzeltmesinden; fix-2'de giderildi) |
| Bugs escaped to production | 0 (canlı ortam yok) |
