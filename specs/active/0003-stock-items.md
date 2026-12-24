# Spec 0003 — Stok kalemi listesi

- Status: In progress
- Mode: lite
- Plan: `specs/plans/0003-plan.md`
- Self-critique: done

## Intent
Müdür ve Sahip, depoda sayılan şeylerin (votka, limon, fıçı bira…) listesini uygulamada tutmak
ister. Reçete, sayım, fire, alış faturası ve kaçak hesabı bu listeye dayanacaktır; bu yüzden her
kalemin tek bir adı ve tek bir temel birimi (ml, g veya adet) olur. Artık kullanılmayan kalem
silinmez, pasife alınır. Başarı: iki rol de listeyi telefondan ya da bilgisayardan eksiksiz ve
çift kayıt olmadan güncel tutar. Miktar, maliyet, alış birimi ve reçete bilinçli olarak bu işin
dışındadır.

## Requirements
- **R-1** Sahip ve Müdür stok kalemlerini aynı yetkiyle görür, ekler, düzenler, pasife alır ve
  yeniden aktife alır.
- **R-2** Her kalemin bir adı ve bir temel birimi vardır; ikisi de zorunludur. Temel birim yalnız
  ml, g veya adet olabilir. Yeni kalemde birim seçili gelmez, kullanıcı bilerek seçer.
- **R-3** Ad 1–100 karakterdir. Baştaki ve sondaki boşluklar atılır, aradaki art arda boşluklar teke
  iner; uzunluk bundan sonra ölçülür. Harfler kullanıcının yazdığı gibi saklanır.
- **R-4** Aynı ad iki kalemde bulunamaz. Karşılaştırmada büyük/küçük harf Türkçe kurallarıyla
  gözetilmez ("limon" = "LİMON"; "ılık" ≠ "ilik"). Pasif kalemlerin adları da sayılır.
- **R-5** Ad ve temel birim sonradan düzenlenebilir. Temel birim, kalem bir reçetede, sayımda, fire
  kaydında veya faturada kullanılana kadar değişebilir. Bugün bu kayıtlar yoktur; kilidi, kalemi
  ilk kullanan özelliğin spec'i getirir.
- **R-6** Kalem silinemez. Pasife alınan kalem adını ve birimini korur, ayrı bölümde görünür ve
  yeniden aktife alınabilir. Pasif kalem de düzenlenebilir; düzenlemek durumunu değiştirmez.

## User experience
- **Flow — ekleme:** ana sayfa → "Stok kalemleri" → "Yeni kalem" → ad ve temel birim → "Kaydet" →
  liste ve başarı mesajı.
- **Flow — düzenleme:** listede kalemin "Düzenle" bağlantısı → dolu form → "Kaydet" → liste ve
  başarı mesajı. Formdaki "Vazgeç" değişiklik yapmadan listeye döner.
- **Flow — pasife alma:** listede "Pasife al" → kalem "Pasif kalemler" bölümüne geçer. Oradaki
  "Aktife al" geri getirir. Geri alınabildiği için onay sorulmaz.
- **States:**
  - Liste, dolu: aktif kalemler ad ve birimle, Türkçe alfabe sırasında. Altında, pasif kalem varsa,
    aynı sırayla "Pasif kalemler" bölümü.
  - Liste, hiç kalem yok: "Henüz stok kalemi yok." ve "Yeni kalem".
  - Liste, yalnız pasif kalem var: "Aktif stok kalemi yok." ve "Pasif kalemler" bölümü.
  - Form, boş alan: ilgili alanın altında "Bu alan zorunludur."
  - Form, uzun ad: "Ad en fazla 100 karakter olabilir."
  - Form, ad kullanılıyor: "Bu adda bir stok kalemi zaten var." Kalem pasifse: "Bu adda pasif bir
    stok kalemi var. Listeden yeniden aktife alabilirsiniz."
  - Form, geçersiz birim (yalnız kurcalanmış istekte): "Geçerli bir temel birim seçin."
  - Her form hatasında yazılanlar alanlarda kalır ve hiçbir şey kaydedilmez.
  - Başarı: "Stok kalemi eklendi.", "Stok kalemi güncellendi.", "Stok kalemi pasife alındı." veya
    "Stok kalemi aktife alındı."
  - Yetkisiz: giriş yapmamış kullanıcı giriş sayfasına yönlenir. İki rol de yetkilidir, başka
    yetkisiz durumu yoktur.
  - Beklenmeyen hata: 0001'deki genel hata sayfası. Yükleniyor durumu yoktur (tam sayfa gönderim).
- **Design reference:** none — the flow above is the design.
- **Accessibility:** 0001'deki kurallar geçerlidir (görünür etiket, ilişkili hata, yalnız klavye,
  görünür odak, 4,5:1 kontrast, 360 px'te yatay kaydırma yok). Satırlardaki düğme ve bağlantıların
  erişilebilir adı kalemin adını da içerir.

## Constraints & out of scope
- Sensitive area: none — liste kâr, marj, gider veya maliyet verisi göstermez.
- `docs/security.md` geçerlidir. Giriş yapmadan açılabilen sayfaların listesi değişmez (0001/AC-5).
- Bu, `Shared` dışındaki ilk modülün ilk sayfasıdır; B-3 (görünümlerin modül ad alanında olduğunu
  doğrulayan test) bu işle kapanır.
- Aynı kalemi iki kişi aynı anda düzenlerse son kaydeden geçerli olur.
- Split: gerekmedi — tek yetenek (liste bakımı), 9 kriter.
- Kapsam dışı: stok miktarı, maliyet, alış birimi ve çevrim katsayısı (alış faturasıyla gelir),
  açık şişe ölçüsü, kategori, barkod, kritik stok uyarısı, arama ve filtre, Excel'den toplu ekleme,
  değişiklik izi (BR-20 yalnız kapanmış kayıtlar için ister), silme.

## Acceptance criteria
- [ ] AC-1 — Sahip ve Müdür ana sayfadaki "Stok kalemleri" bağlantısıyla listeyi açar; ml, g ve adet birimli kalemler ekler. Her kalem listede adı ve birimiyle görünür, "Stok kalemi eklendi." mesajı çıkar.
- [ ] AC-2 — Aktif kalemler Türkçe alfabe sırasındadır (Cin, Çilek, Işıl, İncir, Şeker, Tonik). Hiç kalem yokken ve yalnız pasif kalem varken ilgili boş durum metni görünür; pasif kalem yokken "Pasif kalemler" bölümü görünmez.
- [ ] AC-3 — Boş veya yalnız boşluktan oluşan ad ile seçilmemiş birim kendi altında "Bu alan zorunludur." gösterir. 100 karakterlik ad kabul edilir, 101 karakterlik reddedilir. Listede olmayan bir birim gönderilirse reddedilir. Her hatada yazılanlar formda kalır, hiçbir şey kaydedilmez.
- [ ] AC-4 — "  Beyaz   Rom " "Beyaz Rom" olarak kaydedilir. "Limon" varken "LİMON" ve " limon " eklenemez, başka bir kalemin adı da bunlara çevrilemez; "Ilık" ile "İlik" birlikte bulunabilir. Çakışılan kalem pasifse mesaj bunu söyler. Aynı ad aynı anda iki kez gönderilirse yalnız biri kaydedilir, diğeri genel hata sayfası yerine aynı ad mesajını görür.
- [ ] AC-5 — İki rol de kalemin adını ve temel birimini değiştirir; liste yeni değerleri ve "Stok kalemi güncellendi." mesajını gösterir. Kalem kendi adıyla veya adının yalnız harf büyüklüğü değiştirilerek kaydedilebilir. "Vazgeç" hiçbir şeyi değiştirmez.
- [ ] AC-6 — İki rol de kalemi pasife alır ve yeniden aktife alır; kalem ilgili bölüme geçer, adı ve birimi değişmez, ilgili mesaj görünür. Zaten pasif kalemi pasife (aktif kalemi aktife) alma isteği hata vermez, durumu değiştirmez. Pasif kalem düzenlendiğinde pasif kalır.
- [ ] AC-7 — Giriş yapmamış kullanıcı liste, ekleme ve düzenleme adreslerinde içerik görmez, giriş sayfasına yönlenir. Koruma belirteci taşımayan ekleme, düzenleme, pasife ve aktife alma istekleri reddedilir ve hiçbir şeyi değiştirmez. Var olmayan kalemin adresi "bulunamadı" yanıtı verir. Uygulamada silme işlemi yoktur.
- [ ] AC-8 — Ad, özel karakterler içerse de (ör. `<b>Rom</b> & "Kola"`) listede ve formda yazıldığı gibi görünür, sayfanın yapısını bozmaz.
- [ ] AC-9 — Liste (dolu, boş, 100 karakterlik adla) ve form (boş, hatalı) 360 px genişlikte yatay kaydırma olmadan görünür; alanların etiketleri ve hata ilişkileri, satır düğmelerinin kalem adını içeren erişilebilir adları vardır; akış yalnız klavyeyle tamamlanır, kontrast en az 4,5:1'dir.

## Definition of Done
- [ ] Every acceptance criterion mapped to proof (test or reproducible observation)
- [ ] `scripts/check` green
- [ ] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [ ] Docs / ADRs updated if behavior or architecture changed
- [ ] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 (onaydan sonra yalnız `Sensitive area` satırının yazımı düzeltildi) |
| Fix rounds | 1 |
| Review findings: real / noise / deferred | 2 / 0 / 1 (inceleme + doğrulama; plan kontrolünde ayrıca 4 real) |
| Regressions introduced | 0 |
| Bugs escaped to production | 0 (canlı ortam yok) |
