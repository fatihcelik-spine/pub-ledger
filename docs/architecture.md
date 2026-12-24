# Architecture

> Kararlaştırılmış mimari — hedef değil. Ajanlar plan yapmadan önce bu dosyayı okur.

## System overview
pub-ledger, tek bir ASP.NET Core (.NET 10 LTS) uygulaması ve tek bir PostgreSQL veritabanından
oluşan bir **modüler monolittir**. Arayüz sunucu tarafında render edilir (Razor Pages + HTMX,
mobil öncelikli); ayrı bir SPA veya genel API yoktur. İş hesapları altyapıdan bağımsız
`PubLedger.Core` projesinde, web/veri/kimlik `PubLedger.Web` projesindedir.
Gerekçe (bootstrap 2026-12-17): iki kullanıcı ve tek şube için mikroservis gereksiz karmaşıklık;
Blazor Server zayıf mobil bağlantıda kopma riski taşır, WebAssembly gereksiz ağırdır.

## Solution layout
Kök: `PubLedger.sln`, `global.json`, `Directory.Packages.props`; uygulama projeleri `src/`, test projeleri `tests/` altında.

| Proje | İçerik | Bağımlılığı |
|---|---|---|
| `PubLedger.Core` | Saf alan kodu: `Money`, iş günü, kasa/kaçak/ortalama maliyet/kâr hesapları, iş kuralları | Hiçbir şey (BCL dışı paket yok) |
| `PubLedger.Web` | Razor Pages + HTMX, EF Core `DbContext` + migration'lar (Npgsql), ASP.NET Core Identity, Excel içe aktarma (ClosedXML) | `Core` |
| `PubLedger.Core.Tests` | Birim + mimari testleri (xUnit, ArchUnitNET) | `Core` |
| `PubLedger.Web.Tests` | Web projesinin mimari testleri (Docker'sız) + entegrasyon testleri (WebApplicationFactory + Testcontainers PostgreSQL, AngleSharp) | `Web` |

## Modules / components and ownership
Modüller iki projede aynı adlı klasörlerdir (`Core/<Module>`, `Web/<Module>`). Tek `DbContext` ve migration'lar
`Shared`'dadır; her modül varlıklarını ve EF eşlemesini (`IEntityTypeConfiguration`) kendi klasöründe tutar, `Shared` onları
adıyla bilmez.

| Module | Single responsibility | Owns |
|---|---|---|
| `Shared` | Ortak yapı taşları | `Money`, iş günü hesabı, değişiklik izi (audit), kullanıcı/rol |
| `Sales` | Satış Excel'ini içe aktarmak ve iş günü satışını sunmak | Satış dosyaları, satış satırları, ürün eşleştirmeleri, ürünler ve reçeteler |
| `CashRegister` | Gün sonu ve kasa farkı | Gün sonu, ödeme tipleri ve tutarları, nakit çıkışları, devreden nakit |
| `Suppliers` | Tedarikçi, alış faturası, borç ve vade | Tedarikçiler, alış faturaları ve kalemleri, ödemeler ve mahsuplar |
| `Inventory` | Stok, sayım, fire, kaçak | Stok kalemleri, birim çevrimleri, sayımlar, fire kayıtları, ağırlıklı ortalama maliyet |
| `Profitability` | Aylık kâr ve ürün marjı (yalnız Sahip) | Sabit giderler ve kategorileri |

Alış faturası (`Suppliers`) stok girişini `Inventory`'nin açık arayüzü üzerinden yapar (BR-16).

## Communication rules
- Modüller arası çağrı yalnız hedef modülün `public` arayüzü (servis/sorgu tipi) üzerinden, aynı
  süreç içinde doğrudan metot çağrısıdır. Olay/mesaj kuyruğu yoktur.
- Bir modül başka bir modülün tablolarına/EF varlıklarına doğrudan sorgu atmaz.
- Para hareketi yapan çok modüllü işlem (ör. fatura → stok + borç) tek transaction içinde,
  işlemi başlatan modülün servisinde koordine edilir.

## Forbidden dependencies (make them testable)
1–3'ü mimari testleri (ArchUnitNET; çekirdek `PubLedger.Core.Tests`'te, web `PubLedger.Web.Tests`'te, ortak kural kodu `tests/Architecture/`) denetler; ihlal `scripts/check`'i
kırmızıya düşürür. 4 tip bağımlılığı değil davranış olduğu için ArchUnitNET ile güvenilir
denetlenemez: review'da denetlenir (`docs/conventions.md`, Enforced by tooling dışında).
1. `PubLedger.Core` hiçbir altyapı paketine (`Microsoft.EntityFrameworkCore*`, `Microsoft.AspNetCore*`, `ClosedXML`, `Npgsql*`) ve `PubLedger.Web`'e bağımlı olamaz.
2. Hiçbir modül `Profitability`'ye bağımlı olamaz; `Profitability` diğer modülleri yalnız okur.
3. `CashRegister` ile `Inventory` birbirine bağımlı olamaz; ikisi de yalnız `Sales` ve `Shared`'ı okur.
4. Razor sayfaları (`PubLedger.Web.*.Pages`) para veya tutar hesaplamaz: `Money` aritmetiği ve iş formülleri yalnız `Core`'dadır.

## Deliberately out of scope
- Fatura kesme, bordro, resmi muhasebe (mali müşavir).
- Sipariş alma / POS entegrasyonu — satış yalnız Excel ile gelir.
- Birden fazla şube, TL dışı para birimi, çevrimdışı (offline) çalışma.
- Genel API, mobil uygulama (mobil = duyarlı web).
