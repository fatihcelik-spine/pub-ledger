# Domain

> İş ile insanlar ve ajanlar arasındaki ortak dil. Burada olmayan bir terim için ajan kendi
> anlamını uydurur — eksik terimi buraya ekleyin.

**Ürün.** pub-ledger, tek bir pub için web tabanlı ön muhasebe ve stok kontrol uygulamasıdır.
Siparişler ayrı bir sistemde alınır; müdür oradan aldığı ürün bazlı satış Excel'ini buraya yükler.
Dört amaç: (1) reçete bazlı teorik tüketimi haftalık sayımla karşılaştırıp stok kaçağını görmek,
(2) gün sonu kasa farklarını izlemek, (3) tedarikçi borçlarını ve vadelerini yönetmek,
(4) aylık kârlılığı ve ürün bazlı marjı görmek. Sıra: önce para kontrolü, sonra stok, sonra kârlılık.

**Kullanıcılar.** Sahip (her şeyi görür) ve Müdür (veri girer; kâr, marj ve gider raporlarını
görmez). Sayım, fire ve gün sonu ekranları telefonda rahat kullanılır (mobil öncelikli).

**Kapsam dışı.** Fatura kesme, bordro, resmi muhasebe (mali müşavir yapar); sipariş alma (harici
sistem); birden fazla şube; TL dışında para birimi.

## Ubiquitous language

| Term | Meaning | Notes / not to be confused with |
|---|---|---|
| İş günü (`BusinessDay`) | 06:00'dan ertesi gün 06:00'a kadar (İstanbul saati); açılış tarihiyle anılır. | Takvim günü değil: 18 Ara 03:00'daki satış "17 Ara" iş günüdür. |
| Satış dosyası (`SalesImport`) | Harici sistemden alınan, bir iş gününün ürün bazlı satışı (ürün adı, adet, KDV dahil tutar). | Ödeme tipi kırılımı içermez. 1 dosya = 1 iş günü. |
| Ürün (`Product`) | Menüde satılan kalem; KDV oranı ve reçetesi vardır. | Stok kalemi değildir (bir kokteyl birden çok stok kalemi tüketir). |
| Ürün eşleştirme (`ProductAlias`) | Excel'deki ürün adı ↔ uygulamadaki ürün. | Bilinmeyen ad sessizce atlanmaz. |
| Stok kalemi (`StockItem`) | Depoda sayılan şey (votka, limon, bardak bira fıçısı…); tekil bir adı ve temel birimi vardır. Silinmez, pasife alınır. | Ürün değildir. |
| Temel birim (`BaseUnit`) | ml, g veya adet. Reçete ve sayım bu birime çevrilir. | Alış birimi (70 cl şişe, 24'lü koli) çevrim katsayısıyla dönüştürülür. |
| Reçete (`Recipe`) | Bir ürünün bir adedinin tükettiği stok kalemleri ve temel birim miktarları. | |
| Teorik tüketim (`TheoreticalUsage`) | Satılan adet × reçete; bir dönem için stok kalemi bazında. | Gerçek tüketim sayımdan çıkar. |
| Sayım (`StockCount`) | Bir iş gününün sonuna bağlı tam stok sayımı (haftalık). Açık şişe 0,1 adımla. | |
| Fire (`Wastage`) | Satış dışı çıkış: zayi, ikram, personel tüketimi. Ayrı ekrandan girilir. | Kaçak değildir — açıklanmış kayıptır. |
| Kaçak (`Shrinkage`) | Açıklanamayan stok farkı (BR-12). Miktar ve TL olarak raporlanır. | Fire değildir. |
| Gün sonu (`DayClose`) | Bir iş günü için tahsilatların ve sayılan nakdin girildiği, kapatılan kayıt. | |
| Ödeme tipi (`PaymentType`) | Nakit, kredi kartı, yemek kartı… düzenlenebilir liste. | |
| Devreden nakit (`CarriedCash`) | Önceki gün sonunda sayılan nakit. | |
| Nakit çıkışı (`CashOut`) | Gün içinde kasadan çıkan nakit: masraf, tedarikçiye nakit ödeme, bankaya yatan. | |
| Kasa farkı (`CashDifference`) | Sayılan nakit − beklenen nakit (BR-7). | |
| Tedarikçi (`Supplier`) | Mal alınan firma. | |
| Alış faturası (`PurchaseInvoice`) | Tedarikçiden gelen fatura: kalemler, tutar, vade. Stok girişi + borç. | Satış faturası kesilmez (kapsam dışı). |
| Ödeme (`SupplierPayment`) | Tedarikçiye yapılan, faturaya mahsup edilen (kısmi olabilen) ödeme. | |
| Ağırlıklı ortalama maliyet (`AverageCost`) | Stok kaleminin temel birim maliyeti; her alışta güncellenir (BR-14). | FIFO kullanılmaz. |
| SMM (`CostOfGoodsSold`) | Satılan malın maliyeti = reçete maliyeti × satılan adet. | |
| Sabit gider (`FixedExpense`) | Aylık, kategorili, elle girilen gider (kira, personel toplamı, faturalar). | Bordro detayı yok. |
| Marj (`Margin`) | Ürün bazlı (KDV hariç birim fiyat − reçete maliyeti). | Yalnız Sahip görür. |
| Doğrulama kodu (`Totp`) | Sahip'in telefonundaki doğrulama uygulamasının ürettiği 6 haneli, 30 saniyelik kod; girişin ikinci adımı. | SMS veya e-posta kodu değildir. |
| Kurtarma kodu (`RecoveryCode`) | Telefon yokken doğrulama kodunun yerine geçen tek kullanımlık kod; 10'lu set halinde bir kez gösterilir. | Parolayı sıfırlamaz. |
| Sahip düzeltmesi (`OwnerCorrection`) | Kapanmış kayda yalnız Sahip'in gerekçeli düzeltmesi; değişiklik izi tutulur. | Kayıt doğrudan düzenlenmez. |

## Business rules

**Satış içe aktarma**
- **BR-1:** Bir satış dosyası tam olarak bir iş gününü kapsar. Aynı iş günü için ikinci yükleme reddedilir; yalnız açıkça "değiştir" seçilirse öncekinin yerine geçer.
- **BR-2:** İçe aktarma ya hep ya hiçtir: tek transaction; bir satır hatalıysa hiçbir şey kaydedilmez, kullanıcı satır bazında hata listesi görür.
- **BR-3:** Excel'deki her ürün adı bir ürünle eşleşmelidir. Bilinmeyen ad içe aktarmayı durdurur ve eşleştirme ister; sessizce atlanmaz. Adlar normalize edilerek (kırp + `tr-TR` büyük harf) karşılaştırılır.
- **BR-4:** Excel tutarları KDV dahildir.

**Para**
- **BR-5:** Tüm tutarlar TL'dir ve kuruş cinsinden tam sayı olarak saklanır; kayan nokta kullanılmaz.
- **BR-6:** Kârlılık ve marj KDV hariç hesaplanır. KDV oranı ürün kartında bir alandır; kodda sabit oran yoktur.

**Kasa**
- **BR-7:** Beklenen nakit = devreden nakit + (iş günü Excel cirosu − kart − diğer nakit dışı tahsilatlar) − gün içi nakit çıkışları. Kasa farkı = sayılan nakit − beklenen nakit.
- **BR-8:** Gün sonunda müdür her ödeme tipinin toplamını (kart için POS gün sonu raporu) ve sayılan nakdi girer. Sayılan nakit ertesi iş gününün devreden nakdidir.
- **BR-9:** Kapanmış bir gün sonu düzenlenmez; düzeltme yalnız Sahip düzeltmesiyle yapılır (BR-20).

**Stok**
- **BR-10:** Her stok kaleminin bir temel birimi vardır; reçeteler temel birimle yazılır; alış birimi çevrim katsayısıyla temel birime dönüşür. İki kalem aynı adı taşıyamaz (Türkçe büyük/küçük harf farkı gözetilmez, pasif kalemler dahil). Temel birim, kalem bir reçetede, sayımda, fire kaydında veya faturada kullanıldıktan sonra değişmez.
- **BR-11:** Sayım haftalık, tam sayımdır ve bir iş gününün sonuna bağlanır. Açık şişe 0,1 şişe adımlarıyla girilir.
- **BR-12:** Kaçak = (önceki sayım + alışlar − teorik tüketim − fire) − yeni sayım; stok kalemi bazında, miktar ve TL (ağırlıklı ortalama maliyetle) olarak raporlanır.
- **BR-13:** Fire (zayi, ikram, personel tüketimi) ayrı bir kayıttır; girilmeyen fire kaçak olarak görünür.
- **BR-14:** Stok kaleminin maliyeti ağırlıklı ortalamadır ve her alış faturası kalemiyle güncellenir.
- **BR-15:** Kapanmış bir sayım düzenlenmez; düzeltme yalnız Sahip düzeltmesiyle yapılır (BR-20).

**Tedarikçi**
- **BR-16:** Bir alış faturası tek girişte iki etki yapar: stok girişi ve tedarikçi borcu. Faturada tarih, kalemler, tutar ve vade tarihi vardır.
- **BR-17:** Ödemeler kısmi olabilir ve faturalara mahsup edilir. Tedarikçi borcu = faturalar − ödemeler. Vadesi geçmiş ve 7 gün içinde vadesi gelecek faturalar listelenir.

**Kârlılık**
- **BR-18:** Aylık kâr = KDV hariç ciro − SMM − aylık sabit giderler. Sabit giderler kategorili ve elle girilir.

**Yetki ve kayıt**
- **BR-19:** Müdür kârlılık, marj ve sabit gider raporlarını/verilerini göremez. Alış fiyatlarını görür (fatura girdiği için); bu bilinçli olarak kabul edilmiştir.
- **BR-20:** Kayıtlar fiziksel olarak silinmez. Kapanmış kayıtlara düzeltme yalnız Sahip'in gerekçe yazdığı düzeltmeyle yapılır; kim, ne, ne zaman, eski ve yeni değer izi tutulur.

## Key domain invariants
- Para asla `float`/`double` olarak saklanmaz veya hesaplanmaz (BR-5).
- İş günü tek bir fonksiyonda hesaplanır; başka yerde 06:00 sınırı yeniden yazılmaz.
- Para hareketi yapan her işlem tek transaction'dır; yarım kalmış bir içe aktarma, gün sonu veya fatura olmaz.
- Kâr, marj ve sabit gider verisi Müdür rolüne hiçbir yoldan (sayfa, HTMX parçası, dışa aktarma, sorgu) ulaşmaz.
- Kapanmış gün sonu ve sayım değişmez; geçmiş yalnız izli Sahip düzeltmesiyle değişir.

## Sensitive areas
- **Kasa (`CashRegister`)** — gün sonu, kasa farkı, nakit çıkışları: hata doğrudan para kaybı ya da haksız suçlama demektir.
- **Tedarikçi borcu (`Suppliers`)** — fatura, vade, ödeme mahsubu: hata yanlış ödeme ya da gecikme cezasıdır.
- **Kâr görünürlüğü (`Profitability` + yetki)** — Müdür'den gizlenen veri; izin listesindeki her değişiklik kendi mini-spec'idir (`docs/testing.md`).
- **Satış içe aktarma (`Sales`)** — tüm kasa, stok ve kâr hesaplarının girdisi; hatalı içe aktarma her raporu bozar.
