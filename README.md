# Knížní seznamka a deník

Mapa čtenářských akcí a objevování nových knih v knížní seznamce.

**Vydavatel:** Čtu ve městě, z.s.

## Technologie

- **Mobilní aplikace:** Expo / React Native + TypeScript (`CtuApp.Mobile/`, Android), viz [CtuApp.Mobile/README.md](CtuApp.Mobile/README.md)
- **Původní aplikace:** .NET MAUI (`CTU_App/`, zůstává v repu, dokud nová verze nevyjde)
- **Backend:** ASP.NET Core 10
- **Databáze:** PostgreSQL
- **Kontejnerizace:** Docker / Docker Compose

## Struktura repozitáře

```
CtuApp.Mobile/               # mobilní aplikace (Expo / React Native)
CTU_App/MauiApp1/MauiApp1/   # původní .NET MAUI aplikace (přechodně)
CtuApp.Backend/              # ASP.NET Core Web API backend
docs/                        # rozhodnutí, nasazení, stav a další kroky
```

---

## Backend (ASP.NET Core)

### Požadavky

- .NET 10 SDK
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
   - Firebase service account se do `.env` nedává, `docker-compose.yml` ho načítá jako Docker secret (viz `.env.example`)
   - `EUROMEDIA_LOGIN` / `EUROMEDIA_PASSWORD`, `KOSMAS_ID` – přístupy k B2B partnerům pro import knih
   - `ADMIN_DEVICE_ID`, `ADMIN_WEB_PASSWORD` – přístup do administrace
   - `R2_ACCOUNT_ID`, `R2_ACCESS_KEY_ID`, `R2_SECRET_ACCESS_KEY`, `R2_BUCKET` – noční záloha DB do Cloudflare R2 (volitelné)

`.env` je v `.gitignore` a nesmí se commitovat.

### Spuštění přes Docker Compose

```bash
cd CtuApp.Backend
docker compose up --build
```

API poběží na `http://localhost:5000` (v kontejneru naslouchá na `0.0.0.0:8080`, mapováno na hostitele na port `5000`). PostgreSQL je dostupné navíc na `localhost:5432` (jen pro lokální ladění).

Backend startuje až ve chvíli, kdy je Postgres zdravý (`healthcheck` + `depends_on: condition: service_healthy`), protože při startu aplikuje EF migrace.

Služba `ctu-db-backup` (`backup/`) každou noc ve 3:00 (`BACKUP_HOUR`) udělá `pg_dump -Fc` a nahraje ho do R2 do `s3://$R2_BUCKET/db/`; zálohy starší než `BACKUP_KEEP_DAYS` (30) maže. Ruční záloha: `docker compose run --rm -e RUN_ONCE=1 ctu-db-backup`. Obnova: stáhnout dump a `pg_restore -d knihy_db --clean <soubor>`.

Nasazení nové verze na server (záloha, kontrola, návrat zpět): `docs/DEPLOY_BACKEND_NET10.md`.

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

## Původní aplikace (.NET MAUI)

Nahrazuje ji `CtuApp.Mobile/`. Návod níže platí jen pro starou verzi.

### Požadavky

- .NET 8 SDK s workloadem MAUI (`dotnet workload install maui`)
- Visual Studio 2022 (17.8+) s komponentou „.NET Multi-platform App UI development“, nebo Visual Studio Code s MAUI rozšířením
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

Všechny tři soubory jsou v `.gitignore` a nesmí se commitovat.

### Adresa backendu

Adresa API pro lokální vývoj se nastavuje v konfiguraci HTTP klienta v MAUI projektu (viz `MauiProgram.cs`). Pro testování na fyzickém zařízení v lokální síti je potřeba zadat IP adresu počítače s běžícím backendem (ne `localhost`), a backend musí naslouchat na `0.0.0.0` (viz `docker-compose.yml`).

### Spuštění

```bash
cd CTU_App/MauiApp1/MauiApp1
dotnet build -t:Run -f net8.0-android
```

Nebo otevři `MauiApp1.slnx` ve Visual Studiu a spusť projekt pro cílovou platformu (Android/iOS/MacCatalyst).

---

## Bezpečnostní poznámky

- Žádné produkční heslo, API klíč ani connection string se nesmí commitovat přímo do repozitáře — vždy použij `.env` / lokální kopie `.example` šablon.
- Před nasazením do produkce nastav vlastní silné `JWT_KEY` a heslo databáze; výchozí/ukázkové hodnoty v `appsettings.json` jsou pouze pro lokální vývoj.

---

## Licence

Zdrojový kód je zveřejněn pod licencí [MIT](LICENSE).

Licence se **nevztahuje** na název a značku „Čtu ve městě“, loga, grafiku a fotografie festivalu (viz [NOTICE.md](NOTICE.md)).
Ty zůstávají majetkem spolku Čtu ve městě, z. s., a bez jeho souhlasu je nelze používat.

Nenašli jste v repozitáři něco, co tam být nemá (klíč, heslo, osobní údaj)? Napište prosím na
adresu uvedenou v [zásadách ochrany soukromí](privacy.html), ozveme se a věc hned napravíme.
