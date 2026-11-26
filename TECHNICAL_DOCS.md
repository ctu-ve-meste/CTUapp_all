# Technická dokumentace – Knížní seznamka a deník

Referenční dokument pro vývojáře, AI asistenty a technickou obhajobu (SOČ). Popisuje architekturu, datový model, API a klíčová místa v kódu backendu (`CtuApp.Backend/`) a mobilní aplikace (`CTU_App/MauiApp1/MauiApp1/`). Instalace a provoz jsou popsány v `README.md` – zde se řeší **jak systém funguje uvnitř**.

---

## 1. Architektura systému

### 1.1 High-level přehled

```
┌─────────────────────────┐        HTTPS/JSON, JWT Bearer        ┌──────────────────────────────┐
│   .NET MAUI aplikace     │ ───────────────────────────────────▶ │  ASP.NET Core 8 Web API       │
│   (Android/iOS)          │ ◀─────────────────────────────────── │  (CtuApp.Backend)              │
│   CTU_App/MauiApp1       │                                       │                                │
└─────────────────────────┘                                       └──────────────┬────────────────┘
                                                                                    │ Npgsql / EF Core
                                                                                    ▼
                                                                    ┌──────────────────────────────┐
                                                                    │  PostgreSQL (+ pg_trgm)        │
                                                                    └──────────────────────────────┘

Backend navíc komunikuje s externími systémy:
  - Firebase Cloud Messaging (push notifikace)
  - Google Books API, OpenLibrary (obálky knih)
  - Euromedia / Kosmas / NKP (noční import knižních dat – MARC21, XML feedy)
  - Sentry (chybové monitorování na backendu i v appce)
```

### 1.2 Vrstvy backendu

- **Controllers** – tenká HTTP vrstva (`CtuApp.Backend/Controllers/`), validace vstupu, autorizace, mapování na DTO.
- **Models** – EF Core entity + DTO (`CtuApp.Backend/Models/`).
- **Services** – business logika a integrace s externími zdroji (`CtuApp.Backend/Services/`) – stahování/parsování knižních feedů, SSRF ochrana, push notifikace.
- **Workers** – `BackgroundService` úlohy běžící na pozadí procesu (`CtuApp.Backend/Workers/`) – noční import dat, úklid cache obálek, "zamrazovací" mechanika čtenářského streaku.
- **AppDbContext** – jediný EF Core kontext nad PostgreSQL (`CtuApp.Backend/AppDbContext.cs`), definuje indexy a konverze typů.

Aplikace běží jako jediný ASP.NET Core proces (`Program.cs`), který zároveň hostuje Web API i tři background workery – žádný samostatný job scheduler/queue systém se nepoužívá.

### 1.3 Vrstvy frontendu (.NET MAUI)

- **Pages (`.xaml` + `.xaml.cs`)** – code-behind vzor (ne MVVM/bindingy s ViewModely, ale přímé volání služeb z code-behind stránek): `MainPage`, `MapPage`, `BookDatingPage`, `BookDetailPage`, `MojeKnihyPage`, `SettingsPage`, `ConstentPage`.
- **Services (`Services/`)** – veškerá komunikace s API a platformními SDK: `BookApiService` (HTTP klient k backendu), `FirebaseService` (push notifikace), `DeviceRegistrationService` (orchestrace registrace zařízení), `ThemeService` (světlý/tmavý režim), `JwtHelper` (dekódování JWT na klientovi).
- **Models (`Models/`)** – POCO modely zrcadlící backendová DTO (`Book`, `Author`, `AkceModel`, `Filter`, `CustomPinModel`, `ClusterPin`).
- **Navigace** – `.NET MAUI Shell` (`AppShell.xaml`), 4 záložky s vlastní spodní lištou (`BottomTabBar`): `Denik` (`MainPage`), `Policka` (`MojeKnihyPage`), `Seznamka` (`BookDatingPage`), `Akce` (`MapPage`). Nastavení (`nastaveni`) a detail knihy jsou push stránky. Poslední záložka se ukládá do `Preferences` (`LastTabRoute`, `TabRootPage.OnAppearing`) a `AppShell` ji po studeném startu znovu otevře. Před souhlasem s podmínkami (`ConstentPage`) se Shell vůbec nenačte – `App.xaml.cs` řídí, která stránka je root (`MainPage` aplikace, ne stránka `MainPage.xaml`).
- **Cache dat záložek (`Services/DataCache.cs`)** – singleton v paměti: polička, akce a filtry akcí s časem načtení (čerstvé 3 minuty, pak se při zobrazení ukážou stará data a obnoví se na pozadí). `BookApiService` zneplatní poličku po úspěšném přidání / změně stavu / odebrání knihy. Streak se synchronizuje jen po startu, v `App.OnResume` a po neúspěchu (s minutovým odstupem), s timeoutem 3,5 s; Deník se vždy nejdřív vykreslí z `Preferences`. Mapa vytváří piny znovu jen při změně JSON akcí.
- **Načítání (`Controls/SpinesLoader.cs`, `Controls/CoverLoadingPulse.cs`)** – značkový indikátor z hřbetů „/ | | / | /“ (API jako `ActivityIndicator.IsRunning`, `SlowText` po 5 s, statický při vypnutých animacích systému); zástupný štítek obálky pulzuje jen během `Image.IsLoading` (připojená vlastnost na `Image`, odkaz na štítek před ní).
- **Oznámení po souhlasu** – systémový dotaz se nezobrazuje spolu s tutoriálem: po „Rozumím“ v Deníku vlastní nabídka večerní připomínky, systémový dialog jen po „Ano“ (`MainPage.OfferRemindersAsync`, `Preferences` `ReminderPromptState`).
- **Obálky** – aplikace je načítá přes `GET /api/books/cover/{ean}`; backend je cachuje v `covers/{ean}.jpg`. Negativní cache `covers/{ean}.notfound` se zapisuje jen když všechny zdroje odpověděly jednoznačně, a platí 7 dní (timeout, zrušení klientem a chyby sítě se necachují). Když se obálka nenačte, aplikace v detailu a Seznamce ukáže „Obálka není k dispozici“ (`CoverLoadingPulse.FailedLabel`).
- **Diagnostika pádů (`Services/CrashLog.cs`)** – neošetřené výjimky se zapisují do logcatu s tagem `CtuApp` (`adb logcat -s CtuApp`), i v Release a bez Sentry; nic se neodesílá.
- **DI kontejner** – standardní `MauiAppBuilder.Services` (`MauiProgram.cs`), služby registrovány jako `Singleton`/`Transient`.
- **Texty UI (`Resources/Strings/AppResources.resx`)** – všechny texty, které uživatel vidí, jsou v jednom resx souboru (neutrální jazyk = čeština, `NeutralLanguage=cs`). Silně typovaná třída `CtuApp.Resources.Strings.AppResources` se generuje při buildu (`StronglyTypedClassName` v `CtuApp.csproj`, `Designer.cs` se necommituje), takže funguje ve Visual Studiu i v CI. Použití: v XAML `xmlns:strings="clr-namespace:CtuApp.Resources.Strings"` a `Text="{x:Static strings:AppResources.Klic}"`, v C# `AppResources.Klic` (formátované texty přes `string.Format(AppResources.Klic, …)`). Klíče mají předponu podle obrazovky (`Diary_`, `Shelf_`, `Dating_`, `Events_`, `Settings_`, `BookDetail_`, `Consent_`, `Common_`, …). Případný překlad = přidat `AppResources.en.resx` se stejnými klíči. Do resx nepatří logy, URL a klíče `Preferences`.

---

## 2. Databázové schéma

Databáze je PostgreSQL, přístup přes EF Core (`Npgsql.EntityFrameworkCore.PostgreSQL`). Schéma je řízeno EF Core migracemi (`CtuApp.Backend/Migrations/`), aplikace si při startu sama zavolá `db.Database.Migrate()` (`Program.cs:234-238`) – žádné ruční SQL skripty nejsou potřeba.

### 2.1 Entity a vazby

| Entita | Tabulka | Účel |
|---|---|---|
| `Book` | `books` | Katalog knih (titul, ISBN/EAN, obálka, popis, vydavatel, edice). |
| `Author` | `authors` | Autoři knih. |
| `BookAuthor` | `BookAuthors` (implicitní název EF) | M:N spojovací tabulka Book ↔ Author. |
| `User_Book` | `user_books` | Vztah anonymního zařízení ke knize (přečteno/čtu/chci číst). |
| `UserStreak` | `user_streaks` | Čtenářský streak (série po sobě jdoucích dní) per zařízení. |
| `DeviceCredential` | (default) | Hash tajemství zařízení pro re-autentizaci (JWT refresh). |
| `DeviceToken` | (default) | FCM push token přiřazený k `DeviceId`. |
| `Akce` | (default) | Akce/eventy spolku zobrazované na mapě. |
| `Filter` | (default) | Časově omezené dynamické filtry pro mapu, spravované adminem. |
| `ReportedBook` | (default) | Uživatelem nahlášené chybějící knihy. |

**Vztahy:**
- `Book` 1:N `BookAuthor` N:1 `Author` (klasická M:N vazba s explicitním spojovacím entitou, kompozitní PK `(BookId, AuthorId)`).
- `User_Book` má FK `BookId → Book.Id` (navigační vlastnost `Book`), identita uživatele je `DeviceId` (string) – **v systému neexistuje tabulka uživatelů/účtů**, identita je čistě anonymní per zařízení (viz kapitola 4).
- `UserStreak`, `DeviceToken`, `DeviceCredential`, `ReportedBook` jsou všechny svázány s `DeviceId` (bez cizího klíče, jen indexovaný string sloupec).

### 2.2 Důležité detaily modelování (`AppDbContext.OnModelCreating`)

- **`pg_trgm` extenze** je povolena (`modelBuilder.HasPostgresExtension("pg_trgm")`) a nad `Book.Title`, `Book.Series` a `Author.Name` jsou vytvořeny **GIN trigram indexy** (`HasMethod("gin").HasOperators("gin_trgm_ops")`). To umožňuje rychlé `ILIKE '%dotaz%'` fulltextové vyhledávání i nad velkou tabulkou knih (import dat generuje řádově statisíce záznamů).
- **Unikátní indexy**: `Book.Ean` (klíčové pro upsert logiku importu – kniha se identifikuje podle EAN/ISBN), `Author.Name` (`IX_authors_Name_Unique`), `DeviceCredential.DeviceId`.
- **`User_Book.Status`** je v C# `enum BookStatus { ChciCist, PraveCtu, Precteno }`, ale v DB je uložen jako `text` (`HasConversion<string>()`) – čitelnější pro přímé SQL dotazy/administraci.
- Sloupce `DeviceId` na `DeviceToken`, `User_Book`, `UserStreak` mají výkonnostní indexy (ne unikátní – jedno zařízení může mít víc knih/tokenů).

### 2.3 Migrace

Chronologický přehled (název adresáře = timestamp):

1. `InitialCreate` – základní schéma.
2. `AddGinIndexForBooks`, `AddAuthorAndSeriesGinIndexes` – výkonnostní GIN indexy pro fulltext.
3. `AddAuthorNameUniqueConstraint` – deduplikace autorů.
4. `AddDescriptionNotFoundFlag` → `removedDescriptionNotFoundFlagAddedCoverSource` – iterace na sledování zdroje popisu/obálky knihy (`Book.CoverSource`).
5. `AddDeviceCredentials` – zavedení `DeviceCredential` (bezpečnostní refaktoring auth – viz kapitola 4).
6. `AddFilterTable` – dynamické mapové filtry spravovatelné adminem.
7. `AddIdentifikatorToAkce` – rozšíření `Akce` o `Identifikator` pro filtraci nezávislou na ročníku.

---

## 3. API Reference

Base route všech controllerů je `api/[controller]` (název controlleru bez suffixu `Controller`), kromě `AdminController`, který má pevnou route `api/admin`. Všechny endpointy vyžadují autentizaci (`[Authorize]`) **kromě těch explicitně označených `[AllowAnonymous]** níže.

### 3.1 Auth – `api/auth`

| Endpoint | Auth | Popis |
|---|---|---|
| `POST /api/auth/register` | Anonymous, rate-limit `deviceRegister` (20 req/10 min/IP) | Registrace nového zařízení nebo obnova JWT pro existující. Vstup: `{ deviceId, deviceSecret? }`. První registrace vygeneruje `DeviceSecret` (64 náhodných bajtů, hex) a uloží jeho SHA-256 hash do `DeviceCredential`. Při opakovaném volání se `deviceSecret` ověřuje `CryptographicOperations.FixedTimeEquals` (ochrana proti timing útoku). Výstup: `{ token, deviceSecret? }` (JWT platný 30 dní, obsahuje claim `DeviceId`). Pokud `deviceId` odpovídá `Admin:DeviceId` z konfigurace, vrací `403 Forbid` – admin zařízení nemůže projít touto veřejnou cestou. |

### 3.2 Books – `api/books`

| Endpoint | Auth | Popis |
|---|---|---|
| `GET /api/books/search?query={q}` | JWT | Fulltextové hledání (ILIKE + GIN trgm index) v názvu, edici a autorech, plus přesná shoda EAN. Filtruje jen knihy s validním ISBN prefixem (`978`/`979`). Výsledky se řadí skórovacím algoritmem (přesná shoda titulu +1000, shoda edice +80, shoda autora +70, popularita dle počtu uživatelů v TBR ×10, CZ vydavatel bonus). Vrací max 30 `BookDto`. |
| `GET /api/books/{id}` | JWT | Detail knihy vč. autorů. `404`, pokud neexistuje. |
| `GET /api/books/dating` | JWT | Vrátí "seznamkový" feed ~50 knih: 15 nejnovějších + zbytek náhodně vybraných z cache platné 12 h (`IMemoryCache`, chráněno semaforem proti cache stampede), vyloučeny knihy, které má zařízení už v TBR. Finální pořadí je promícháno v paměti. |
| `GET /api/books/cover/{ean}` | **Anonymous** | Vrátí obálku knihy jako JPEG. Řetězec zdrojů (souběžně, první úspěšný vyhraje): URL z DB → OpenLibrary → Google Books API. Výsledek se cachuje na disk (`wwwroot/covers/{ean}.jpg`), negativní výsledek jako `.notfound` marker soubor (negativní cache). `ean` je validován regexem `^[a-zA-Z0-9]+$` a cesta je ověřena proti path traversal (`Path.GetFullPath` + `StartsWith`). |
| `POST /api/books/report` | JWT | Nahlásí chybějící knihu podle názvu (`{ title }`, max 150 znaků). Deduplikace per `DeviceId` + název (case-insensitive) mezi nevyřešenými hlášeními. |

### 3.3 UserBooks – `api/userbooks`

Vše vyžaduje JWT, identita se čte z claimu `DeviceId` v tokenu.

| Endpoint | Popis |
|---|---|
| `GET /api/userbooks/check?bookId={id}` | Vrací `bool` – je kniha v TBR (to-be-read) seznamu zařízení. |
| `POST /api/userbooks/add?bookId={id}` | Přidá knihu do seznamu se statusem `ChciCist` (idempotentní – pokud tam už je, nic se nemění). |
| `GET /api/userbooks/list` | Vrátí všechny knihy zařízení jako `List<BookDto>` vč. `StatusIndex`. |
| `DELETE /api/userbooks/{bookId}` | Odebere knihu ze seznamu. |
| `PUT /api/userbooks/{bookId}/status` | Body `{ statusIndex }` (0=ChciCist, 1=PraveCtu, 2=Precteno). `400`, pokud hodnota není platná hodnota enumu. |

### 3.4 UserStreak – `api/userstreak`

| Endpoint | Popis |
|---|---|
| `GET /api/userstreak` | Vrátí aktuální streak zařízení (`{ currentStreak, currentFreezes, lastReadDay }`). Pokud záznam neexistuje, vytvoří se výchozí (0 streak, 1 "mrazík", `lastReadDay` = včera). |
| `POST /api/userstreak/read` | Označí dnešek jako přečtený den. Logika: čtení dva dny po sobě → streak +1; vynechané dny se odečítají z `CurrentFreezes` (pokud jich je dost, streak se zachrání); jinak streak padá na 1. Každých 50 dní aktivního streaku přidá +1 mrazík. |

### 3.5 Akce (eventy na mapě) – `api/akce`

| Endpoint | Auth | Popis |
|---|---|---|
| `GET /api/akce` | Anonymous | Seznam všech akcí. |
| `POST /api/akce` | AdminOnly | Vytvoří akci (`Nazev, Popis, Obrazek, WebUrl, Lat, Lng, Datum, Rocnik, Identifikator?`). Pokud `Identifikator` chybí, dopočítá se z `Rocnik`. |
| `PUT /api/akce/{id}` | AdminOnly | Update akce. |
| `DELETE /api/akce/{id}` | AdminOnly | Smaže akci. |
| `GET /api/akce/image/{jmenoSouboru}` | Anonymous | Vrátí obrázek akce z `wwwroot/akce_fotky/` (path traversal ochrana přes `Path.GetFileName` + `Path.GetFullPath`). |

### 3.6 Filter – `api/filter`

| Endpoint | Auth | Popis |
|---|---|---|
| `GET /api/filter` | Anonymous | Vrátí aktivní filtry pro mapu (`IsActive == true` a aktuální čas v intervalu `From..To`), jako `{ filterName, filterValue }`. Slouží k dynamickému zapínání sezónních/kampaňových filtrů bez nutnosti release appky. |

### 3.7 Device – `api/device`

Vše vyžaduje JWT.

| Endpoint | Popis |
|---|---|
| `GET /api/device` | Vrátí seznam `DeviceToken` záznamů patřících aktuálnímu `DeviceId`. |
| `POST /api/device/register` | Uloží/aktualizuje FCM push token (`string` v body) pro dané zařízení. Pokud token existuje pod jiným `DeviceId`, přepíše se (typicky reinstall appky na jiném zařízení). |

### 3.8 Security – `api/security`

| Endpoint | Auth | Popis |
|---|---|---|
| `DELETE /api/security/delete-data` | JWT | GDPR-styl "right to be forgotten" – smaže všechny `user_books`, `DeviceTokens`, `ReportedBooks` a `UserStreaks` patřící danému `DeviceId`. |

### 3.9 Admin – `api/admin`

Celý controller má `[EnableRateLimiting("strict")]` (10 req/min).

| Endpoint | Auth | Popis |
|---|---|---|
| `POST /api/admin/login` | Anonymous, rate-limit `adminLogin` (5 req/15 min/IP) | Body `{ password }`, porovnává se konstantním časem (`FixedTimeEquals`) s `Admin:WebPassword`. Vrací krátkodobý (8 h) JWT s claimem `AdminAccess=true`. |
| `PUT /api/admin/books/reported/{id}/resolve` | AdminOnly | Označí nahlášenou knihu za vyřešenou a pošle push notifikaci uživateli, který ji nahlásil. |
| `POST /api/admin/notifications/send-to-device` | AdminOnly | Pošle push notifikaci konkrétnímu `DeviceId` (`{ targetDeviceId, title, message }`). |
| `POST /api/admin/notifications/send-to-all-devices` | AdminOnly | Broadcast notifikace všem registrovaným zařízením, dávkováno po 500 (limit Firebase). |

### 3.10 Autorizační politika `AdminOnly`

Definována v `Program.cs` a vyhodnocována v `AdminAuthorizationHandler`. Přístup se udělí, pokud JWT obsahuje buď:
- claim `DeviceId` shodný s `Admin:DeviceId` z konfigurace (fyzické admin zařízení), **nebo**
- claim `AdminAccess=true` (vydáno přes `POST /api/admin/login` po zadání hesla).

Fallback autorizační politika aplikace (`options.FallbackPolicy`) vyžaduje autentizovaného uživatele pro **jakýkoli** endpoint bez explicitního `[AllowAnonymous]` – tedy "secure by default".

---

## 4. Zabezpečení a autentizace

### 4.1 Model identity – anonymní zařízení, ne uživatelské účty

Aplikace nemá registraci/login uživatelů (žádné jméno, e-mail, heslo). Identitou je **`DeviceId`** – klientem vygenerované `Guid`, uložené v `SecureStorage` (`BookApiService.GetDeviceIdAsync`, `CTU_App/MauiApp1/MauiApp1/Services/BookApiService.cs:375-390`). Do backendu se posílá jen jednou při registraci; veškerá další autentizace jde přes JWT.

### 4.2 Tok registrace a obnovy tokenu (`POST /api/auth/register`)

1. Klient vygeneruje/načte `DeviceId` (`Guid`) a zavolá `register` bez `deviceSecret`.
2. Server vytvoří `DeviceCredential` (uloží jen **SHA-256 hash** tajemství, ne tajemství samo), vygeneruje 64bajtové náhodné `DeviceSecret` a vrátí ho spolu s JWT (platnost 30 dní, claim `DeviceId`).
3. Klient uloží `DeviceJwtToken` i `DeviceSecret` do `SecureStorage`.
4. Při každém volání API klient zkontroluje lokálně (bez ověření podpisu, jen dekódováním payloadu) expiraci JWT (`BookApiService.IsTokenExpiredOrExpiringSoon`) – pokud vyprší do 1 dne, provede se tichý refresh: znovu zavolá `register`, tentokrát **s** `deviceSecret`.
5. Server ověří `deviceSecret` porovnáním hashů konstantním časem (`CryptographicOperations.FixedTimeEquals`) a vydá nový JWT.

Tento návrh (krátkodobý JWT + dlouhodobý `DeviceSecret` pro tichý refresh) nahradil dřívější přístup s pětiletou platností tokenu – zkracuje časové okno zneužitelnosti uniklého JWT, aniž by uživatel musel cokoliv znovu potvrzovat.

### 4.3 JWT konfigurace

- Middleware: `Microsoft.AspNetCore.Authentication.JwtBearer`, standardní validace `Issuer`, `Audience`, `Lifetime`, `IssuerSigningKey` (`Program.cs:176-189`).
- Klíč (`Jwt:Key`) se čte z konfigurace/secrets a **musí mít alespoň 32 znaků** – jinak aplikace při startu vyhodí `InvalidOperationException` (`Program.cs:17-21`), takže nejde nasadit s triviálním/prázdným klíčem.
- Podepisování: `HmacSha256` (symetrický klíč sdílený mezi vydavatelem a validátorem – jde o interní, ne externí OAuth flow).
- Secrets (JWT klíč, DB connection string, Google Books API klíč, Firebase service account, admin heslo) se **necommitují do repozitáře** – viz `README.md` pro konfigurační kanály (env proměnné / `appsettings`/Docker secrets).

### 4.4 Admin autorizace

Dvoucestný přístup popsaný v 3.10 – buď fyzické admin `DeviceId`, nebo dočasný token po zadání hesla (`POST /api/admin/login`). Přihlašovací endpoint má vlastní přísný rate limiter (`adminLogin`, 5 pokusů/15 min/IP) oddělený od obecného `strict` limiteru, právě kvůli krátkému heslu náchylnému na brute-force.

### 4.5 SSRF ochrana (`Services/SsrfProtection.cs`)

Endpoint pro stahování obálek (`GET /api/books/cover/{ean}`) fetchuje obrázky z URL uložených v databázi (pocházejí z externích feedů) i z Google Books – tedy z ne zcela důvěryhodných zdrojů. Ochrana:

- Vlastní `HttpClient` (`"SafeImageFetch"`) má `SocketsHttpHandler.ConnectCallback` přesměrovaný na `SsrfProtection.ConnectAsync`.
- Validace cílové IP adresy (`IsPublicAddress` – blokuje loopback, RFC1918 privátní rozsahy, CGNAT, link-local vč. `169.254.169.254` cloud metadata endpointu, multicast) probíhá **těsně před samotným TCP handshake**, ne jen jednou při DNS resolve. Tím se eliminuje DNS rebinding TOCTOU okno – i kdyby útočník změnil DNS záznam mezi resolve a connectem, socket se stejně připojí jen na adresu ověřenou přímo v tu chvíli.
- Doplňkově `IsFetchableExternalUrl` (v `BooksController`) odmítá non-HTTP(S) schémata a loopback URI ještě před předáním do HTTP klienta.

### 4.6 Rate limiting (`Microsoft.AspNetCore.RateLimiting`)

Čtyřúrovňový systém (`Program.cs:84-126`):

| Limiter | Rozsah | Limit |
|---|---|---|
| Globální (per-IP) | všechny endpointy | 100 req/min |
| `strict` | ručně aplikováno atributem, používá celý `AdminController` | 10 req/min |
| `adminLogin` | `POST /api/admin/login` | 5 req/15 min |
| `deviceRegister` | `POST /api/auth/register` | 20 req/10 min |

### 4.7 Ostatní bezpečnostní opatření

- **CORS**: striktní whitelist jen pro `https://ctuvemeste.cz` a `https://www.ctuvemeste.cz` (`StrictCors` policy) – mobilní klient CORS nepodléhá, toto chrání případný webový přístup.
- **Path traversal ochrana**: endpointy servírující soubory ze souborového systému (`cover/{ean}`, `akce/image/{jmenoSouboru}`) validují, že výsledná absolutní cesta začíná v očekávaném base adresáři (`Path.GetFullPath` + `StartsWith`), a `Akce` navíc používá `Path.GetFileName` k odstranění jakékoli cesty ze vstupu.
- **Sentry**: `SentrySdk.ConfigureScope` napojuje `DeviceId` z JWT claimu jako Sentry User ID pro snazší trasování chyb per zařízení (`Program.cs:213-228`), ale citlivé hlavičky (`Authorization`, `Cookie`) jsou explicitně odstraněny před odesláním (`SetBeforeSend`/`SetBeforeBreadcrumb` na klientovi, `MauiProgram.cs:44-61`).
- **`ForwardedHeaders`**: aplikace běží za reverzní proxy (Docker/Traefik-styl nasazení), takže `X-Forwarded-For`/`X-Forwarded-Proto` se respektují pro správné IP v rate-limiteru a logách.

---

## 5. Důležitá místa v kódu frontendu

### 5.1 `Services/BookApiService.cs` – centrální HTTP klient

Jediné místo, kudy appka mluví s backendem. Klíčové vlastnosti:

- `EnsureAuthenticatedAsync()` – zajišťuje platný JWT před každým autentizovaným voláním (viz 4.2), chráněno `SemaphoreSlim` proti souběžným refreshům z více částí UI najednou.
- Metody 1:1 kopírují API endpointy z kapitoly 3 (`SearchBooksAsync`, `GetBookDetailAsync`, `AddToTbrAsync`, `GetTbrListAsync`, `UpdateStatusAsync`, `GetDatingBooksAsync`, `ReportMissingBookAsync`, `RegisterPushTokenAsync`, `DeleteDeviceDataAsync`, `getFiltersFromDB`, `PullUserStreakAsync`, `MarkReadTodayAsync`).
- Každá metoda obaluje volání do `SentrySdk.StartTransaction` – backend i frontend tedy sdílí jednotné distribuované trasování výkonu přes Sentry.
- `BaseUrl` je `const string` napojená na `MauiProgram.ApiBaseUrl`, která se přepíná podle `#if DEBUG` (lokální IP v LAN) / release (produkční doména) – **typický zdroj chyb při lokálním vývoji** je zapomenuté přehození IP adresy vývojářského stroje v `MauiProgram.cs:12-17`.

### 5.2 `Services/DeviceRegistrationService.cs` – orchestrace startu appky

Wrapper zajišťující, že se `EnsureAuthenticatedAsync()` (JWT) a registrace FCM push tokenu provedou přesně jednou za běh appky (`_registeredInSession` flag + `SemaphoreSlim` zámek), i když je voláno z více míst (start appky i `ConnectivityChanged` event po obnovení internetu).

### 5.3 `Services/FirebaseService.cs` – push notifikace

Naslouchá `CrossFirebaseCloudMessaging` eventům:
- `TokenChanged` – při rotaci FCM tokenu (běžné chování Firebase SDK) se automaticky re-registruje na backendu.
- `NotificationReceived` – při doručení push zprávy v popředí appky ji ručně zobrazí jako lokální notifikaci (`Plugin.LocalNotification`), protože FCM foreground notifikace se na Androidu nezobrazují automaticky.

### 5.4 `Services/JwtHelper.cs`

Čistě klientská, needestruktivní dekódování JWT payloadu (base64url decode, bez ověření podpisu – to je vždy odpovědnost serveru). Používá se pro extrakci `DeviceId` z tokenu tam, kde appka potřebuje znát vlastní identitu bez dalšího API volání.

### 5.5 `Services/ThemeService.cs`

Statická třída spravující světlý/tmavý/systémový režim, persistovaná přes `Preferences`. Volá se z `App.xaml.cs` konstruktoru **před** vykreslením prvního framu (`InitializeTheme()`), aby nedošlo k "bliknutí" špatným tématem při startu.

### 5.6 `App.xaml.cs` – vstupní bod a routing podle souhlasu

`MainPage` aplikace (root visual) se rozhoduje podle `Preferences.Get("AgreedToLegal", false)`:
- **Ne** → zobrazí se `ConsentPage` (GDPR/souhlas se zpracováním), Shell navigace ani Firebase se vůbec neinicializují.
- **Ano** → `AppShell` (plná navigace, 5 tabů dle 1.3).

Obsahuje také custom mapování pinů pro Google Maps na Androidu (`MapPinHandler.Mapper`) – rozlišuje `ClusterPin` (shluk více akcí, viz `MapPage`) od `CustomPinModel` (jednotlivá akce s obrázkem podle ročníku).

### 5.7 `MapPage.xaml.cs` – klientský clustering pinů

Nejsložitější stránka frontendu (~660 řádků). Namísto posílání předpočítaných clusterů ze serveru počítá shlukování **lokálně na klientovi** podle aktuálně viditelného výřezu mapy (`VisibleRegion`):
- Výřez se dělí na mřížku `ClusterGridSize × ClusterGridSize` (14×14) buněk – velikost buňky je tedy vždy konstantní podíl aktuálního zoomu, takže hustota shluků se přirozeně přizpůsobuje přiblížení.
- Pod prahem `ClusterDisableRegionSpanDegrees` (0.05° ≈ 5.5 km) se clustering úplně vypíná a vykreslují se jednotlivé piny.
- Přepočet je debouncovaný (500 ms) přes `CancellationTokenSource`, aby rychlé posouvání/zoomování mapy nezpůsobilo zahlcení UI vlákna.
- Filtrování akcí (ročníky + dynamické DB filtry z `GET /api/filter`) se řídí jednou množinou `_activeFilters` jako single source of truth.

**Životní cyklus dat (`OnAppearing`)**: Před jakýmkoli načítáním se čeká na `Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>()`; pokud oprávnění chybí, vyžádá se `Permissions.RequestAsync<...>()` a pokud uživatel odmítne, metoda se ukončí (`return`) – mapa se dál nenačítá a zůstane prázdná. **Poloha uživatele se přitom nikde explicitně nečte ani nezobrazuje** – oprávnění slouží jen k tomu, aby nativní Google Maps vrstva (`MyLocationEnabled`, nastavené v XAML) mohla zobrazit modrou tečku a tlačítko na vycentrování; appka žádnou vlastní geolokační logiku (timeouty, `Geolocation.GetLocationAsync`) neřeší, spoléhá se čistě na vestavěné chování mapové komponenty po udělení oprávnění. Po schválení oprávnění se souběžně (`Task.WhenAll`) stáhnou akce (`NactiAkceZBackendu`) a dynamické DB filtry (`_apiService.getFiltersFromDB`), pro každou akci se vytvoří `CustomPinModel` (piny se ukládají do interního `VsechnyPiny`, ale do `CTUMap.Pins` se nevkládají hromadně – naplnění provede až `ScheduleVisiblePinsRender`), mapa se přesune na výchozí výřez (ČR, poloměr 300 km) a nakonec se zavolá `ScheduleVisiblePinsRender(debounce: false)` jako pojistka pro případ, že se `VisibleRegion` po `MoveToRegion` nezmění (a tedy nepřijde `PropertyChanged` event, který by jinak render vyvolal). Na konci se podle `Preferences.Get("HasSeenMapTutorial", false)` zobrazí/skryje tutorial overlay.

**Offline cache akcí (`NactiAkceZBackendu`)**: Nejprve se zkusí `GET {BaseUrl}/Akce`; při úspěchu se JSON zapíše na disk (`FileSystem.AppDataDirectory/akce_cache.json`) a rovnou deserializuje. Při chybě sítě (`catch (Exception)`) se místo pádu zkusí načíst poslední uložená verze ze stejného souboru – appka tedy funguje i bez připojení, pokud už jednou úspěšně stáhla data. Pokud neexistuje ani cache, vrátí se prázdný seznam.

**Nativní vzhled pinů (Android, `OnMapHandlerChanged` + `App.xaml.cs`)**: Po vytvoření nativního handleru mapy (`CTUMap.HandlerChanged`) se pod `#if ANDROID` získá podkladová `Android.Gms.Maps.MapView` a přes `GetMapAsync` (vlastní `IOnMapReadyCallback` implementace `MapCallBack`) se počká na `GoogleMap` instanci. Pokud je aktivní tmavý režim (`Application.Current.RequestedTheme == AppTheme.Dark`), načte se `map_style.json` z Android assetů a aplikuje se přes `SetMapStyle` – to řeší, že Google Maps SDK nemá vlastní automatický dark mode. Skutečné vykreslení ikon pinů (odlišné od defaultní červené kapky) je řešeno mimo `MapPage`, v `App.xaml.cs` přes `MapPinHandler.Mapper.AppendToMapping("CustomPinImage", ...)` – to je globální mapování handleru volané pro každý pin/`ClusterPin` bez ohledu na to, na jaké stránce se vykresluje: pro `ClusterPin` se přes `ClusterPinBitmapFactory.GetOrCreate` vygeneruje/cachuje bitmapa s číslem (počet akcí ve shluku) a nastaví se jako marker s kotvou uprostřed (`Anchor(0.5f, 0.5f)`); pro `CustomPinModel` se podle `RocnikAkce` dohledá drawable resource (`pin_{rocnik}`, fallback `pin_0`), zmenší se na třetinu původní velikosti (`CreateScaledBitmap`) a ukotví se ke spodnímu středu (`Anchor(0.5f, 1.0f)`, tj. špička pinu ukazuje na souřadnici). iOS varianta je připravena jako neaktivní šablona (`#if IOS`, ekvivalentní logika nad `MKAnnotationView`), protože projekt zatím necílí `net9.0-ios`.

**Klik na pin akce (`OnPinMarkerClicked`) a bottom sheet**: Potlačí se výchozí nativní info-bublina (`e.HideInfoWindow = true`) a místo ní se naplní a vysune vlastní bottom sheet (`Sheet`, `TranslateTo` s `Easing.SpringOut`). Popis akce (`akce.Popis`, HTML z DB) se převede na čistý text metodou `HtmlToPlainText` (viz níže), obrázek se nastaví přes `akce.ObrazekUrl` (řeší 5.8), a uloží se URL webu a souřadnice akce do polí `_currentWebUrl`/`_eventLatitude`/`_eventLongitude` pro pozdější použití v akcích sheetu. Stavový štítek akce (proběhlo/právě probíhá/za X min/zítra) se počítá porovnáním aktuálního času s `akce.Datum` – vstupní `DateTimeKind.Unspecified` se explicitně přetypuje na `Utc` a převede na lokální čas (`ToLocalTime`), protože PostgreSQL/EF Core vrací `DateTime` bez kind informace. Trvání akce není v DB, odhaduje se fixně na 1,5 h (`assumedDuration`).

**Otevření odkazu akce (`OnWebButtonClicked`)**: Tlačítko ve sheetu neotevírá `WebView` uvnitř appky, ale systémový prohlížeč přes `Launcher.OpenAsync(uri)`. Bezpečnostně je vstup ošetřen dvakrát: `Uri.TryCreate` s `UriKind.Absolute` (odmítne relativní/neplatné URL) a explicitní kontrola `uri.Scheme == Uri.UriSchemeHttps` (odmítne `http://`, `file://`, `javascript:` apod.) – bez shody se tlačítko chová jako no-op. Appka tedy žádný vestavěný `WebView` komponent pro tento účel neobsahuje.

**Navigace k akci (`OnNavigateButtonClicked`)**: Primárně se použije nativní `Microsoft.Maui.ApplicationModel.Map.OpenAsync` (otevře systémovou mapovou appku s pěší navigací, `NavigationMode.Walking`) na uložené `_eventLatitude`/`_eventLongitude`. Pokud volání selže (např. zařízení nemá žádnou mapovou aplikaci), `catch` blok otevře fallback – Google Maps directions URL s invariantně formátovanými souřadnicemi (`CultureInfo.InvariantCulture`, aby desetinná čárka místo tečky na lokalizovaných zařízeních nerozbila URL) přes `Browser.OpenAsync`.

**Gesto bottom sheetu (`OnPanUpdated`)**: Ruční implementace "flick to dismiss/expand" nad `PanGestureRecognizer`. Během tažení (`GestureStatus.Running`) se ukládá poslední zaznamenaný svislý posun (`_lastTotalY`), protože `e.TotalY` je při dokončení gesta (`GestureStatus.Completed`) nespolehlivě nulové. Z uplynulého času (`_panStartTime`) a `_lastTotalY` se dopočítá rychlost tažení v px/ms; překročení prahu 0,5 px/ms se považuje za "švih" (flick) a společně s absolutní pozicí (`Sheet.TranslationY > 400`) rozhoduje, zda se sheet doanimuje do zavřené pozice, do plně otevřené, nebo se vrátí do výchozí polohy (`_yBase`).

**Sanitizace HTML popisu (`HtmlToPlainText`)**: Tři předkompilované statické regexy (`RegexOptions.Compiled`) převádí HTML popis akce (z Kosmas/administrátorského vstupu) na čistý text pro `Label`, který HTML nerenderuje: `<li>` tagy se nahradí odrážkou `\n• `, `<br>`/`<p>`/`</p>` zalomením řádku a zbylé tagy se odstraní. Následuje `WebUtility.HtmlDecode` (entity jako `&amp;`) a normalizace prázdných řádků (`Split`/`Trim`/`Where`/`Join`). Pokud vstup neobsahuje žádný `<` znak, regexy se vůbec nespouští (rychlá cesta pro čistý text).

### 5.8 Modely frontendu vs. backendu

Frontendové modely (`Models/BookModel.cs`, `AkceModel.cs`, `FilterModel.cs`) **duplikují** tvar backendových DTO ručně (žádný sdílený projekt/NuGet balíček s kontrakty) a navíc přidávají klientskou prezentační logiku:
- `Book.DisplayCover` – sestaví URL na `GET /api/books/cover/{ean}` z EAN, s fallbackem na lokální `no_cover.png`.
- `AkceModel.ObrazekUrl` – rozlišuje, zda `Obrazek` je už absolutní URL (externí zdroj) nebo jen název souboru (pak sestaví URL na `GET /api/akce/image/{soubor}`).
- Obě třídy mají vlastní `#if DEBUG` přepínač base URL – **stejná duplicita/riziko jako u `MauiProgram.ApiBaseUrl`**, při změně vývojářské IP je nutné upravit na více místech (`MauiProgram.cs`, `BookModel.cs`, `AkceModel.cs`, `MapPage.xaml.cs`).
