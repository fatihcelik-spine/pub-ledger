# Spec 0002 — İki adımlı doğrulama ve parola sıfırlama

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0002-plan.md`
- Self-critique: done
- Supersedes: 0001/AC-1 ve 0001/AC-4 — yalnız `Sahip` hesabı için; `Müdür` için ikisi de aynen geçerlidir

## Intent
Sahip'in hesabı kâr, marj ve gider dahil her şeyi görür; parolası ele geçse bile başkası bu hesaba
girememelidir. Bu yüzden Sahip, parolasından sonra telefonundaki doğrulama uygulamasının 6 haneli
kodunu girer. Telefonunu kaybederse kurtarma koduyla, parolasını unutursa sunucuda çalıştırılan
komutla erişimini geri kazanır. Başarı: canlıya çıkmanın önündeki kimlik doğrulama engeli kalkar.
SMS veya e-postayla kod, e-postayla parola sıfırlama ve hesap yönetimi ekranı bilinçli olarak
yapılmaz.

## Requirements
- **R-1** İkinci adım yalnız `Sahip` hesaplarında vardır; orada zorunludur, kapatılamaz ve her
  girişte istenir. `Müdür` girişi değişmez.
- **R-2** İkinci adımı kurulu olmayan Sahip (yeni ya da 0001'de açılmış hesap) doğru paroladan
  sonra kurulum yapar. Kurulum; anahtarı doğrulama uygulamasına ekleme, uygulamanın ürettiği kodu
  girme ve kurtarma kodlarını kaydettiğini onaylama adımlarından oluşur. Onaya kadar hiçbir şey
  kurulmuş sayılmaz; yarım kalan kurulum sonraki girişte yeni bir anahtarla baştan başlar.
- **R-3** Parolasını girmiş ama ikinci adımı veya kurulumu bitirmemiş kişi giriş yapmış sayılmaz:
  kendi giriş adımından başka hiçbir şey görmez. Bu ara durum 10 dakika sonra biter ve parola
  yeniden istenir.
- **R-4** 6 haneli kod 30 saniyede bir değişir. Telefon saatindeki küçük sapma için bir önceki ve bir
  sonraki kod da kabul edilir. Kabul edilmiş bir kod, daha eski kodlarla birlikte, bir daha geçmez.
- **R-5** 10 kurtarma kodu üretilir ve yalnız bir kez gösterilir. Her biri bir kez, 6 haneli kodun
  yerine geçer. Yazarken büyük/küçük harf, boşluk ve tire fark etmez.
- **R-6** Hatalı parola, hatalı 6 haneli kod ve hatalı kurtarma kodu hesabın aynı sayacını artırır;
  art arda 5 hatada hesap 15 dakika kilitlenir. Sahip'in sayacı yalnız doğru parolayla sıfırlanmaz,
  giriş tamamen bitince sıfırlanır. Güvenlik sayfasındaki hatalı denemeler de sayılır.
- **R-7** Sahip, güvenlik sayfasında yeni telefon tanıtabilir ve kurtarma kodlarını yenileyebilir.
  İkisi de parola ile birlikte 6 haneli kod veya kurtarma kodu ister. Yeni telefon tanıtıldığında
  eski telefon ve eski kurtarma kodları, kodlar yenilendiğinde eski kodlar geçersiz olur. Değişiklik
  onaylanana kadar eskiler geçerli kalır. Değişiklikten sonra hesabın diğer oturumları düşer.
- **R-8** Sunucudaki parola sıfırlama komutu her iki roldeki hesapta çalışır: yeni parolayı ekranda
  göstermeden iki kez sorar, kilidi kaldırır ve hesabın açık oturumlarını düşürür. Parola kuralı
  0001'dekiyle aynıdır. İkinci adım değişmez.
- **R-9** Ayrı bir sunucu komutu Sahip'in ikinci adımını sıfırlar: eski telefon ve kurtarma kodları
  geçersiz olur, açık oturumlar düşer, sonraki girişte kurulum yeniden istenir. Parola ve kilit
  değişmez.
- **R-10** Veritabanının bir kopyası, tek başına, ikinci adımı geçmeye yetmez.
- **R-11** Parola saklama ayarı güçlendirildiğinde, eski ayarla saklanan parola doğru parolayla
  girişte kendiliğinden yeni ayara geçer; kullanıcı bunu fark etmez, açık oturumları düşmez (B-4).

## User experience
- **Flow — ilk giriş:** Sahip parolasını girer → kurulum ekranı → karekodu okutur ya da anahtarı elle
  girer → 6 haneli kodu yazar → 10 kurtarma kodunu görür → "Kodları kaydettim" → açmak istediği sayfa.
- **Flow — sonraki girişler:** parola → 6 haneli kod → açmak istediği sayfa. Telefon yoksa kod
  ekranından "Kurtarma kodu kullan" → kurtarma kodu → aynı sayfa.
- **Flow — güvenlik sayfası:** ana sayfa → "Güvenlik" → "Yeni telefon tanıt" veya "Kurtarma kodlarını
  yenile" → parola ve kod → yeni kurulum veya yeni kodlar → "Kodları kaydettim" → güvenlik sayfası.
- **States:**
  - Kurulum: karekod, elle girilebilen anahtar, kod alanı, "Doğrula" düğmesi.
  - Kurtarma kodları: 10 kod, "Bu kodlar bir daha gösterilmez. Telefonunuzdan ayrı bir yerde
    saklayın.", "Kodları kaydettim" düğmesi.
  - Kod, boş: tek alan ("Doğrulama kodu"), "Giriş yap", "Kurtarma kodu kullan", "Vazgeç" (giriş
    sayfasına döner). Kurtarma kodu ekranı aynı düzendedir, "Doğrulama kodu kullan" ile geri döner.
  - Eksik alan (bütün ekranlar): ilgili alanın altında "Bu alan zorunludur."
  - Kod hatalı, süresi geçmiş, kullanılmış veya hesap kilitli: "Kod doğrulanamadı. Art arda 5 hatalı
    denemede hesap 15 dakika kilitlenir." Alan boşalır.
  - Güvenlik sayfasında onay başarısız: "Bilgiler doğrulanamadı. Art arda 5 hatalı denemede hesap 15
    dakika kilitlenir." Alanlar boşalır; hangisinin hatalı olduğu söylenmez.
  - Ara durum süresi doldu: giriş sayfasında "Giriş süresi doldu. Lütfen yeniden giriş yapın."
  - Güvenlik sayfası: "İki adımlı doğrulama açık", kalan kurtarma kodu sayısı, iki işlem düğmesi.
    Değişiklikten sonra "Yeni telefon tanıtıldı." veya "Kurtarma kodları yenilendi."
  - Kurtarma koduyla girişten sonra ana sayfada: "Kurtarma koduyla giriş yaptınız. Kalan kod: N."
    ve güvenlik sayfasına bağlantı.
  - Yetkisiz: Müdür "Güvenlik" bağlantısını görmez; adresi açarsa "Bu sayfaya erişiminiz yok."
  - Beklenmeyen hata: 0001'deki genel hata sayfası. Yükleniyor durumu yoktur (tam sayfa gönderim).
- **Design reference:** none — the flow above is the design.
- **Accessibility:** 0001'deki kurallar geçerlidir (görünür etiket, ilişkili hata, yalnız klavye,
  4,5:1 kontrast, 360 px'te yatay kaydırma yok). Karekodun metin karşılığı elle girilen anahtardır.
  Kod alanı telefonda sayı klavyesi açar.

## Constraints & out of scope
- Sensitive area: Kâr görünürlüğü (yetki) — Sahip hesabının korunması ve yalnız Sahip'e açık ilk sayfa.
- `docs/security.md` geçerlidir. Giriş yapmadan açılabilen sayfaların listesi değişmez (0001/AC-5).
- Anahtar, kodlar ve parola hiçbir günlük kaydında veya hata mesajında yer almaz. Komut çıktısında
  parola görünmez.
- Karekod uygulamanın içinde üretilir; anahtar hiçbir dış servise gönderilmez.
- **Kabul edilen risk:** kurulumdan önce parolayı bilen biri kendi telefonunu tanıtabilir. Kurulum
  belgesi, hesap açılır açılmaz kurulum yapılmasını söyler.
- **Canlı kullanım kısıtı:** bu spec tamamlanınca 0001'deki iki adımlı doğrulama engeli kalkar;
  barındırma ve yedekleme (B-1) açık kalır.
- Split: proposed 0002 iki adımlı doğrulama, 0003 parola sıfırlama + B-4; kept as one — Fatih Çelik,
  ikisi de aynı giriş, kilit ve oturum kurallarına dokunuyor ve canlıdan önce ikisi de gerekli.
- Kapsam dışı: SMS/e-posta kodu, parmak izi/güvenlik anahtarı (passkey), "bu cihazı hatırla", Müdür
  için ikinci adım, uygulama içinden parola değiştirme, e-postayla sıfırlama, hesap yönetimi ekranı,
  güvenlik olaylarının kaydı ve bildirimi.

## Acceptance criteria
- [x] AC-1 — İkinci adımı kurulu olmayan Sahip doğru paroladan sonra kurulum ekranını görür; geçerli kod ve "Kodları kaydettim" onayından sonra istediği sayfa açılır. Hatalı kod kurulumu bitirmez. Onaydan önce bırakılan kurulumdan sonraki giriş, farklı bir anahtarla yeniden kurulum ister ve eski anahtarın kodu geçmez.
- [x] AC-2 — İkinci adımı kurulu Sahip'e doğru paroladan sonra kod sorulur; doğru kodla istediği sayfa açılır (uygulama dışına işaret eden dönüş adresinde ana sayfa), adını ve rolünü görür. Müdür yalnız parolayla girer ve kod ekranı görmez.
- [x] AC-3 — Yalnız parolasını girmiş Sahip, ana sayfa ve güvenlik sayfası dahil hiçbir korumalı adreste içerik görmez. Paroladan 10 dakika sonra gönderilen doğru kod reddedilir ve giriş sayfası süre dolduğunu söyler; 10 dakika dolmadan kabul edilir.
- [x] AC-4 — Şimdiki, bir önceki ve bir sonraki 30 saniyelik kod kabul edilir; iki önceki ve iki sonraki reddedilir. Kabul edilmiş kod ve ondan eski kodlar ikinci kez geçmez; aynı kod aynı anda iki kez gönderilirse yalnız biri giriş yapar.
- [x] AC-5 — Kurulumda birbirinden farklı 10 kurtarma kodu bir kez gösterilir. Her kod bir kez girişi tamamlar, ikinci kullanımda ve aynı anda iki kez gönderildiğinde ikincisi reddedilir; harf büyüklüğü, boşluk ve tire farkı girişi engellemez. Girişten sonra kalan kod sayısı görünür; hiç kod kalmadığında 6 haneli kodla giriş çalışmaya devam eder.
- [x] AC-6 — Hatalı parola, 6 haneli kod ve kurtarma kodu hangi sırayla girilirse girilsin 5. art arda hatada hesap kilitlenir; 15 dakika dolmadan doğru parola ve doğru kod reddedilir, dolunca kabul edilir. Araya giren doğru parola Sahip'in sayacını sıfırlamaz; tamamlanan giriş sıfırlar. Hatalı kod ile kilitli hesap kod ekranında aynı mesajı gösterir. Aynı anda gönderilen denemeler 5 sınırını aşamaz.
- [x] AC-7 — Güvenlik sayfasında yeni telefon tanıtma ve kod yenileme, doğru parola ile doğru kod birlikte verilmeden başlamaz; hatalı deneme R-6'daki sayaca yazılır. Onaydan sonra eski telefonun kodları (yeni telefonda) ve eski kurtarma kodları reddedilir, yenileri kabul edilir, işlemi yapan oturum açık kalır, diğer oturumlar düşer. Onaylanmadan bırakılan işlemde eskiler geçerli kalır.
- [x] AC-8 — Müdür güvenlik sayfasında ve işlemlerinde "Bu sayfaya erişiminiz yok." görür, hiçbir değişiklik yapamaz; ana sayfasında "Güvenlik" bağlantısı yoktur. Koruma belirteci taşımayan kod, kurulum ve güvenlik istekleri reddedilir.
- [x] AC-9 — Parola sıfırlama komutu Sahip ve Müdür hesabında yeni parolayı geçerli kılar: eski parola reddedilir, açık oturumlar düşer, kilitli hesap hemen giriş yapabilir, Sahip'in telefonu ve kurtarma kodları çalışmaya devam eder. Bilinmeyen kullanıcı adı, 11 veya 129 karakterlik parola ya da farklı iki giriş anlaşılır hata ve başarısız çıkış kodu verir, hiçbir şeyi değiştirmez. Parola çıktıda görünmez.
- [x] AC-10 — İkinci adımı sıfırlama komutundan sonra Sahip'in açık oturumları düşer, eski telefon ve kurtarma kodları geçmez, doğru parola yeni kurulum ister; parola ve kilit değişmez. Bilinmeyen kullanıcı adı, Müdür hesabı veya ikinci adımı kurulu olmayan Sahip anlaşılır hata ve başarısız çıkış kodu verir, hiçbir şeyi değiştirmez.
- [x] AC-11 — Veritabanında kayıtlı değerlerin hiçbiri doğrulama anahtarını veya kurtarma kodlarını okunur biçimde içermez. Uygulama yeniden başlatıldıktan sonra kurulu telefon ve kurtarma kodları çalışmaya devam eder.
- [x] AC-12 — Eski ayarla saklanan bir parola doğru parolayla girişte yeni ayara geçer; sonraki giriş aynı parolayla çalışır ve hesabın diğer açık oturumları düşmez. Hatalı parola saklanan değeri değiştirmez.
- [x] AC-13 — Kurulum, kurtarma kodları, kod, kurtarma kodu, güvenlik ve erişim yok ekranları 360 px genişlikte yatay kaydırma olmadan görünür; alanların etiketleri ve hata ilişkileri vardır, akış yalnız klavyeyle tamamlanır, kontrast en az 4,5:1'dir. Boş alan kendi altında "Bu alan zorunludur." gösterir.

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
| Fix rounds | 1 |
| Review findings: real / noise / deferred | 2 / 1 / 3 (inceleme + doğrulama; plan kontrolünde ayrıca 12 real) |
| Regressions introduced | 1 (L-4, L-1 düzeltmesinden; B-8 olarak ertelendi) |
| Bugs escaped to production | 0 (canlı ortam yok) |
