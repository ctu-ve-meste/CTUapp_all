# Expo appka (Fáze 1) – stav, neověřené věci a další kroky

Navazuje na `docs/intent/prechod-na-expo.md`. Kód: `CtuApp.Mobile/`, návod: `CtuApp.Mobile/README.md`.

## Jak bylo ověřeno

- **Automaticky:** `tsc --noEmit`, `expo lint`, jest (logika deníku, streaku, várky seznamky, prahu swipu,
  stavů a filtrů akcí, shlukování pinů, převodu HTML, JWT, dat).
- **Web náhled (Playwright, Chromium) proti lokálnímu backendu na .NET 10 v Dockeru** s testovacími daty:
  souhlas → registrace zařízení, Deník (Čtu → série 1, kalendář), Polička (hledání, přidání, stav, odebrání,
  nahlášení), detail knihy (z cache i přímým odkazem), Seznamka (tažení, ✕/♥), Akce (seznam, filtry, detail,
  mapa s piny a shlukem, panel u pinu), Nastavení (motiv, smazání dat → návrat na souhlas), světlý i tmavý motiv,
  návrat na poslední tab po znovunačtení.
- **Android:** `expo prebuild` + `./gradlew assembleRelease` (arm64, Gradle 9.4, compileSdk 37) **prošel**:
  APK `cz.ctuvemeste.app`, `versionCode 15`, `versionName 2.0.0`, Hermes bundle, nativní MapLibre, Firebase/Sentry
  moduly se zkompilovaly. Podepsáno jen debug klíčem; config plugin pro upload klíč ověřen v `prebuild` výstupu,
  samotný podpis upload klíčem a `bundleRelease` v GitHub Actions zatím **neproběhl** (chybí secrets).

## Neověřeno na zařízení (nutno projít na telefonu před vydáním)

Emulátor v cloudovém prostředí neběží (bez KVM), takže nic z tohoto nebylo spuštěno na Androidu:

- vykreslení a výkon celé appky na telefonu, gesta dotykem (swipe karet, stažení panelu akce), haptika, zpět tlačítko
- **mapa MapLibre na Androidu** a dlaždice Mapy.com s reálným klíčem (na webu ověřeno jen bez klíče – server
  odpovídá 401, tj. formát URL `/v1/maptiles/basic/256@2x/{z}/{x}/{y}?apikey=` je rozpoznaný, ne ověřený s klíčem)
- **push**: získání FCM tokenu, `POST /api/device/register`, doručení notifikace z adminu (potřebuje
  `google-services.json` pro `cz.ctuvemeste.app`)
- lokální připomínky 19:00 / 20:30, oprávnění k notifikacím a poloze (Android 13+), tečka polohy na mapě
- `expo-secure-store` (Keystore), přežití zabití procesu (návrat na tab + data z cache)
- Sentry na zařízení (potřebuje DSN)
- podpis upload klíčem a přijetí AAB v Play Console jako update `versionCode 15` stávající appky

Doporučený postup: interní testování v Play Console → projít seznam výše na reálném telefonu (ideálně i na Xiaomi,
kde se našly bugy z 23. 11.).

## Stav známých bugů a připomínek

`BUGS_2026-11-23.md` (B) a `REDESIGN_FOLLOW_UP.md` (F, O) z větve `redesign/ctuapp-2027`:

| # | Stav v nové appce |
|---|---|
| B1 pomalý Deník | ✅ kreslí se z lokálních dat, sync na pozadí s timeoutem 4 s, jen start/resume/akce |
| B2 tutoriál až po načtení | ✅ rozhoduje se synchronně z lokálního stavu |
| B3 / B6 pády Nastavení a detailu knihy | ✅ příčina byla v MAUI (trimming/AOT, bindingy); v RN jiný kód – **na zařízení neověřeno** |
| B4 oříznutý prázdný stav | ✅ prázdné stavy mimo seznam, „server nedostupný“ odlišeno od „nic nenalezeno“ |
| B5 velké gesto swipe | ✅ práh ~15 % šířky karty + švihnutí, bez korekce hustoty |
| B7 seznam akcí otevíral sheet | ✅ ze seznamu plná stránka detailu, sdílená komponenta |
| B8 průhledný sheet | ✅ neprůhledný panel přes celou výšku, ✕ a stažení |
| B9 Google Maps nevykreslí | ✅ Google Maps nahrazeny MapLibre + Mapy.com (bez SHA-1 a billingu) |
| B10 návrat z pozadí → Deník | ✅ poslední tab + persistovaná cache dat |
| B11 přepnutí tabu vše načítá | ✅ react-query cache (5 min čerstvé, persistence), pull-to-refresh, invalidace po změnách |
| B12 CI bez secrets | ✅ release workflow bere vše z GitHub Secrets; chybějící Firebase/Sentry/Mapy klíč appku neshodí |
| B13 výpadek serveru / healthcheck | ✅ backend: healthcheck Postgresu + `depends_on: service_healthy` |
| F1 Akce bez polohy | ✅ akce a filtry vždy, poloha jen pro tečku + odkaz do nastavení |
| F2 JWT v e-mailu podpory | ✅ jen Device ID, verze appky a OS |
| F3 odebrání schované v Pickeru | ✅ 3 stavy + samostatná ikona koše, polička i detail stejně |
| F4 historie kalendáře jen v telefonu | ⏳ vyžaduje změnu API (viz níže); zatím lokálně |
| F5 smazání dat ukončí appku | ✅ návrat na souhlas, vyčištěn SecureStore a lokální data; ⏳ `DeviceCredential` na serveru zůstává (API) |
| F6 den čtení v UTC | ⚠️ částečně: tlačítko a kalendář podle lokálního dne; server dál počítá v UTC (API) |
| F7 tichý timeout hledání | ✅ indikátor a viditelná chyba |
| F8 mapa se resetuje | ✅ pamatuje poslední pohled |
| F9 podpora na gmailu | ✅ adresa na doméně ctuvemeste.cz (jedna konstanta v `src/config.ts`) |
| F10 mrtvý kód, timer | ✅ nová appka bez nich; doutnák běží jen při zobrazené obrazovce |
| O2 shluky na mapě | ✅ ponechány (mřížka v px), klepnutí přiblíží |
| O3 barva ročníku na jednom místě | ✅ `rocnikColors` v `tokens.ts`, piny se kreslí z barvy |
| O7 Google vs. Mapy.com | ✅ Mapy.com |
| 14 jediná kniha v Poličce není nahoře | ✅ v RN se neprojevuje – seznam je zarovnaný nahoru |
| 15 indikátory načítání | ✅ `SpinesLoader` (vlna hřbetů, po 5 s „Server odpovídá pomalu…“) místo všech koleček; obálky pulzují během načítání |
| 16 JWT v e-mailu podpory | ✅ Device ID, verze + build, systém, „přihlášení platné do“, poslední sync – bez tokenu |
| 17 moc dialogů po souhlasu | ✅ nabídka „Večerní připomínka“ až po tutoriálu, systémový dotaz jen po „Ano“, „Teď ne“ → ještě jednou po 1. Čtu – **na zařízení neověřeno** (web notifikace nemá) |
| 18 chybí info o neúspěšné obálce | ✅ „Obálka není k dispozici“ v detailu a v Seznamce |
| 19 negativní cache obálek | ✅ backend převzal opravu z `fix/bugs-2026-11-23`; **po nasazení smazat** `find ./covers -name '*.notfound' -delete` |
| test APK 26. 11. | ✅ vlastní dialogy a toasty místo systémových (např. „Zkopírováno“), větší logo v ikoně |
| ostatní | tykání všude, `cs-CZ` formáty dat, brandovaný výběr stavu místo nativního Pickeru, HTML popisy převedené na text |

## Návrh změn API (mimo Fázi 1 – pravidlo „API se kvůli appce nemění“)

1. **Den čtení v `Europe/Prague`** (`UserStreakController.MarkRead` + `StreakFreezeBackgroundService`):
   počítat `DateOnly` v pražském čase místo UTC. Bez změny kontraktu.
2. **`delete-data` maže i `DeviceCredential`** – po smazání nezůstane žádný záznam o zařízení. Bez změny kontraktu.
3. **Historie čtení na serveru** (F4): např. `GET /api/userstreak/history?from=&to=` → `{ readDays: [], frozenDays: [] }`
   a ukládání dnů v `POST /read`. Appka pak historii nahraje jednorázově a bude ji brát ze serveru.

## Co potřebuje vlastník

- API klíč **Mapy.com** (developer.mapy.com), omezit na appku → secret `MAPY_API_KEY`
- **`google-services.json`** z Firebase pro balíček `cz.ctuvemeste.app` → secret `GOOGLE_SERVICES_JSON_BASE64`
- **upload keystore** MAUI appky + hesla → secrets `ANDROID_UPLOAD_*`
- **Sentry DSN** (volitelně auth token pro source mapy)
- případně novou schránku podpory (změna jen v `CtuApp.Mobile/src/config.ts`)

## Poznámky k doladění (zatím neprovedeno – vlastník zkontroluje po testu APK)

Sentry a „Smazat moje data“:

- Do Sentry jde jen SHA-256 otisk Device ID (ne Device ID, jméno, e-mail ani token). Po smazání dat appka
  vytvoří nové Device ID, takže stará hlášení už s nikým nepropojí. Z appky je smazat nejde (jen ručně v Sentry).
- **Sentry (nastavení projektu):** zapnout „Prevent Storing of IP Addresses“ a nastavit krátké uchování dat (např. 30 dní).
- **`privacy.html`:** doplnit, že chybová hlášení obsahují jen otisk Device ID, mažou se automaticky po X dnech
  a tlačítko „Smazat data“ se na ně nevztahuje (teď text říká „uchováváme… dokud nám nezašlete žádost o výmaz“
  a u Sentry „propojena s Device ID“).
- **Appka:** v `src/lib/resetApp.ts` po smazání dat zavolat `Sentry.setUser(null)`, aby do restartu nešla hlášení
  se starým otiskem.

Autor „neuveden“ (z testu 26. 11., backend až později):

- „Neznámý autor“ píše appka, když kniha nemá v databázi žádného autora. „neuveden“ je doslovné jméno autora
  z dat dodavatele (Kosmas / Euromedia / NKP) – v kódu appky ani backendu není.
- **Návrh (backend):** při importu (`Services/*ParserService.cs`) zahodit zástupná jména autorů („neuveden“, „neznámý“,
  „kolektiv autorů“ apod. – seznam ověřit v DB: `SELECT "Name", count(*) FROM authors a JOIN "BookAuthors" ba ON ba."AuthorId" = a."Id" GROUP BY 1 ORDER BY 2 DESC LIMIT 50`)
  a jednorázově vyčistit stávající vazby; appka pak ukáže „Neznámý autor“ jednotně.
