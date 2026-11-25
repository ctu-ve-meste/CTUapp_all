# Knížní seznamka a deník

Mapa čtenářských akcí a objevování nových knih v knížní seznamce.

**Vydavatel:** Čtu ve městě, z.s.

## Technologie

- **Frontend:** .NET MAUI (Android, iOS, MacCatalyst)
- **Backend:** ASP.NET Core 8
- **Databáze:** PostgreSQL
- **Kontejnerizace:** Docker / Docker Compose

## Struktura repozitáře

```
CTU_App/MauiApp1/MauiApp1/   # .NET MAUI klientská aplikace
CtuApp.Backend/              # ASP.NET Core Web API backend
```

---

## Backend (ASP.NET Core)

### Požadavky

- .NET 8 SDK
- Docker + Docker Compose (doporučeno pro lokální běh s PostgreSQL)

### Nastavení proměnných prostředí

Backend čte citlivé hodnoty z proměnných prostředí (přes `docker-compose.yml` a `.env`), ne z `appsettings.json`.

1. Zkopíruj šablonu a doplň vlastní hodnoty:

   ```bash
   cd CtuApp.Backend
   cp .env.example .env
   ```

2. Vyplň v `.env` mimo jiné:
   - `DB_PASSWORD` – heslo k PostgreSQL databázi
   - `GOOGLE_BOOKS_API_KEY` – API klíč pro Google Books
   - `JWT_KEY` – náhodný dlouhý řetězec pro podepisování JWT tokenů
   - `SENTRY_DSN` – DSN pro chybové hlášení (volitelné)
   - `FIREBASE_SERVICE_ACCOUNT_JSON` – JSON service account pro Firebase Cloud Messaging (volitelné)
   - `EUROMEDIA_LOGIN` / `EUROMEDIA_PASSWORD`, `KOSMAS_ID` – přístupy k B2B partnerům pro import knih
   - `ADMIN_DEVICE_ID`, `ADMIN_WEB_PASSWORD` – přístup do administrace

`.env` je v `.gitignore` a nesmí se commitovat.

### Spuštění přes Docker Compose

```bash
cd CtuApp.Backend
docker compose up --build
```

API poběží na `http://localhost:5000` (v kontejneru naslouchá na `0.0.0.0:8080`, mapováno na hostitele na port `5000`). PostgreSQL je dostupné navíc na `localhost:5432` (jen pro lokální ladění).

### Spuštění lokálně bez Dockeru

```bash
cd CtuApp.Backend
dotnet restore
dotnet run
```

V tomto případě je potřeba mít lokálně běžící PostgreSQL a odpovídající `ConnectionStrings:DefaultConnection` nastavený buď v `appsettings.Development.json`, nebo přes proměnné prostředí (`ConnectionStrings__DefaultConnection`).

### Migrace databáze

```bash
dotnet ef database update
```

---

## Frontend (.NET MAUI)

### Požadavky

- .NET 10 SDK s workloadem MAUI pro Android (`dotnet workload install maui-android`); projekt cílí na `net10.0-android36.0` (MAUI 10.0.110)
- Visual Studio 2026 (nebo aktuální Visual Studio 2022 s podporou .NET 10) s komponentou „.NET Multi-platform App UI development“, nebo Visual Studio Code s MAUI rozšířením
- Pro Android build: Android SDK (instaluje se automaticky s workloadem)

### Nastavení proměnných a klíčů

Frontend obsahuje několik konfiguračních souborů se secrets, které nejsou součástí repozitáře a je nutné je vytvořit lokálně podle přiložených `.example` šablon:

| Šablona | Cílový soubor | Účel |
|---|---|---|
| `CTU_App/MauiApp1/MauiApp1/Secrets.cs.example` | `Secrets.cs` | Sentry DSN pro sledování chyb v mobilní appce |
| `CTU_App/MauiApp1/MauiApp1/Platforms/Android/Resources/values/secrets.xml.example` | `secrets.xml` | Google Maps API klíč pro Android |
| `CTU_App/MauiApp1/MauiApp1/Platforms/Android/google-services.json.example` | `google-services.json` | Konfigurace Firebase (push notifikace) pro Android |

Postup:

```bash
cd CTU_App/MauiApp1/MauiApp1
cp Secrets.cs.example Secrets.cs
cp Platforms/Android/Resources/values/secrets.xml.example Platforms/Android/Resources/values/secrets.xml
cp Platforms/Android/google-services.json.example Platforms/Android/google-services.json
```

Do zkopírovaných souborů (`Secrets.cs`, `secrets.xml`, `google-services.json`) doplň vlastní hodnoty:

- **Sentry DSN** – z projektu na [sentry.io](https://sentry.io)
- **Google Maps API klíč** – z [Google Cloud Console](https://console.cloud.google.com/) (povolené Maps SDK for Android)
- **Firebase konfigurace** – stažením `google-services.json` z Firebase Console pro daný Android projekt (`com.companyname.CtuApp`)

Všechny tři soubory jsou v `.gitignore` a nesmí se commitovat. Aplikace se spustí i bez nich (bez map, push notifikací a Sentry) –
chybějící `google-services.json` ani zástupný Sentry DSN start neshodí.

V GitHub Actions (`.github/workflows/android-apk.yml`) se soubory vytvoří z repozitářových secrets uložených jako base64
celého souboru: `CTU_SECRETS_XML_B64`, `CTU_GOOGLE_SERVICES_JSON_B64`, `CTU_SECRETS_CS_B64` (volitelně podpis:
`CTU_KEYSTORE_B64`, `CTU_KEYSTORE_PASSWORD`, `CTU_KEY_ALIAS`, `CTU_KEY_PASSWORD`). Base64 vyrobíš příkazem
`base64 -w0 soubor` (Linux), `base64 -i soubor` (macOS) nebo v PowerShellu
`[Convert]::ToBase64String([IO.File]::ReadAllBytes("soubor"))`.

### Adresa backendu

Adresa API pro lokální vývoj se nastavuje v konfiguraci HTTP klienta v MAUI projektu (viz `MauiProgram.cs`). Pro testování na fyzickém zařízení v lokální síti je potřeba zadat IP adresu počítače s běžícím backendem (ne `localhost`), a backend musí naslouchat na `0.0.0.0` (viz `docker-compose.yml`).

### Spuštění

```bash
cd CTU_App/MauiApp1/MauiApp1
dotnet build -t:Run -f net10.0-android36.0
```

Nebo otevři `CtuApp.sln` ve Visual Studiu a spusť projekt pro Android.

Texty uživatelského rozhraní jsou v `Resources/Strings/AppResources.resx` (viz TECHNICAL_DOCS, oddíl 1.3).

---

## Bezpečnostní poznámky

- Žádné produkční heslo, API klíč ani connection string se nesmí commitovat přímo do repozitáře — vždy použij `.env` / lokální kopie `.example` šablon.
- Před nasazením do produkce nastav vlastní silné `JWT_KEY` a heslo databáze; výchozí/ukázkové hodnoty v `appsettings.json` jsou pouze pro lokální vývoj.
