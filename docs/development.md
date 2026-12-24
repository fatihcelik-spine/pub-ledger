# Development

> Yerel kurulum. Canlı ortam henüz kararlaştırılmadı (`specs/backlog.md`, B-1).

## Gereksinimler
- .NET SDK (`global.json`'daki sürüm) ve çalışan bir Docker.
- Güvenilen yerel sertifika, bir kez: `dotnet dev-certs https --trust`

## Kurulum
1. `.env.example` dosyasını `.env` olarak kopyalayın, `POSTGRES_PASSWORD` değerini yazın.
2. Veritabanını başlatın: `docker compose up -d --wait`
3. Bağlantı ayarını repo dışında saklayın (parolayı `.env`'dekiyle aynı yazın):
   `dotnet user-secrets --project src/PubLedger.Web set "ConnectionStrings:PubLedger" "Host=localhost;Port=55432;Database=publedger;Username=publedger;Password=<parola>"`
4. Veritabanını hazırlayın: `dotnet run --project src/PubLedger.Web -- migrate`

## Hesap açma
Parola gizli olarak iki kez sorulur (12–128 karakter). Rol `Sahip` veya `Müdür` olur; seçenekler bu sırayla yazılır.

```
dotnet run --project src/PubLedger.Web -- user add --username idil --name "İdil Yılmaz" --role Sahip
```

Sahip hesabını açar açmaz bir kez giriş yapıp ikinci adımı kurun: kurulumdan önce parolayı bilen biri kendi
telefonunu tanıtabilir. Kurulum, karekodu bir doğrulama uygulamasıyla okutmayı ve 10 kurtarma kodunu telefondan
ayrı bir yere kaydetmeyi ister.

## Erişim sorunları
- Parola unutuldu (iki rol): yeni parola gizli olarak iki kez sorulur, kilit kalkar, açık oturumlar kapanır.
  İkinci adım değişmez.
  `dotnet run --project src/PubLedger.Web -- user reset-password --username idil`
- Telefon değişti, eskisi veya bir kurtarma kodu duruyor: uygulamada Güvenlik → "Yeni telefon tanıt".
- Telefon ve kurtarma kodları kayıp ya da anahtarlık dizini kayıp (yalnız Sahip): sonraki giriş yeni kurulum ister.
  Parola ve kilit değişmez.
  `dotnet run --project src/PubLedger.Web -- user reset-two-factor --username idil`

## Anahtarlık
Çerezleri ve doğrulama anahtarını koruyan anahtarlık geliştirmede kullanıcı profilinde durur, ayar istemez.
Başka her ortamda kalıcı bir dizin gerekir, yoksa sunucu açılmaz: `KeyRing__Path=/kalici/dizin`. Dizini
veritabanı yedeğiyle aynı yere koymayın (`docs/security.md`).

## Çalıştırma
`dotnet run --project src/PubLedger.Web` → <https://localhost:7443>

## Şema değişikliği
`dotnet tool restore`, ardından
`dotnet ef migrations add <Ad> --project src/PubLedger.Web -o Shared/Data/Migrations`.
Uygulama açılırken migration çalıştırmaz; `migrate` komutu bilinçli bir adımdır.

## Doğrulama
`./scripts/check` (tam) veya `./scripts/check --fast` (Docker'sız). Kurallar: `docs/testing.md`.
