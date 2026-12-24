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

## Çalıştırma
`dotnet run --project src/PubLedger.Web` → <https://localhost:7443>

## Şema değişikliği
`dotnet tool restore`, ardından
`dotnet ef migrations add <Ad> --project src/PubLedger.Web -o Shared/Data/Migrations`.
Uygulama açılırken migration çalıştırmaz; `migrate` komutu bilinçli bir adımdır.

## Doğrulama
`./scripts/check` (tam) veya `./scripts/check --fast` (Docker'sız). Kurallar: `docs/testing.md`.
