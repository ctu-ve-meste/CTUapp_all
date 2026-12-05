# CtuApp.Mobile – Knižní seznamka a deník (Expo)

Nová mobilní aplikace Čtu ve městě: **Expo SDK 58 (React Native + TypeScript)**. Nahrazuje .NET MAUI appku
v `CTU_App/` (ta zůstává v repu, dokud nová verze nevyjde). Rozhodnutí: `docs/intent/prechod-na-expo.md`.

- Android, `applicationId` **`cz.ctuvemeste.app`** (update stávající appky v Play Store), `versionCode` od **15**
- stejné API backendu (`TECHNICAL_DOCS.md`, kap. 3), anonymní `deviceId` + `deviceSecret` → JWT
- mapy: **MapLibre + dlaždice Mapy.com** (ne Google Maps)
- push: **nativní FCM token** → `POST /api/device/register` (FirebaseAdmin na backendu beze změny)
- texty UI: jen v `src/i18n/cs.ts` (čeština, tykání)

## Spuštění

```bash
cd CtuApp.Mobile
npm ci
cp .env.example .env.local     # doplň hodnoty (viz níže)
npm run web                    # náhled v prohlížeči (bez push, mapa přes maplibre-gl)
npm run android                # dev build na připojeném telefonu / emulátoru (vyžaduje Android SDK)
```

Expo Go **nestačí** (MapLibre a push jsou nativní moduly) – používá se vlastní dev build (`npx expo run:android`).
Varianta `APP_VARIANT=development` má `applicationId cz.ctuvemeste.app.dev`, takže jde mít vedle produkční appky.

Kontroly (totéž běží v CI):

```bash
npm run check    # tsc --noEmit, expo lint, jest
```

### Proměnné prostředí (`.env.local`, v CI GitHub Secrets)

| Proměnná | Význam |
|---|---|
| `EXPO_PUBLIC_API_URL` | adresa API, výchozí produkce `https://cvm.vzdyonline.cz/api`. Emulátor → lokální backend: `http://10.0.2.2:5000/api` |
| `EXPO_PUBLIC_MAPY_API_KEY` | klíč z developer.mapy.com (omezit na appku). Bez něj mapa ukáže jen piny bez podkladu |
| `EXPO_PUBLIC_SENTRY_DSN` | Sentry DSN, prázdné = Sentry vypnuté |
| `google-services.json` | soubor z Firebase pro `cz.ctuvemeste.app` (šablona `google-services.json.example`). Bez něj se appka sestaví, jen nefunguje push |

Žádné z těchto hodnot se necommitují (`.gitignore`).

## Struktura

```
src/app/            obrazovky (expo-router): (tabs)/index=Deník, policka, seznamka, akce; kniha/[id], akce/[id], nastaveni, consent
src/api/            HTTP klient (JWT, re-registrace, timeouty), endpointy, DTO, react-query cache
src/auth/           SecureStore identita, dekódování JWT
src/features/       logika obrazovek (denik, books, seznamka, akce)
src/components/     sdílené UI podle redesignu 2027 (tlačítka, čipy, karty, hlavička, tab bar, tutoriál…)
src/theme/tokens.ts design tokeny (barvy light/dark, barvy ročníků, typografie) – jediné místo pro barvy
src/i18n/cs.ts      všechny texty
plugins/            config plugin pro podpis release buildu
scripts/            generování PNG ikon/splash ze SVG brandu
```

Vzhled odpovídá redesignu na větvi `redesign/ctuapp-2027` (`Resources/Styles/*.xaml`). Nový ročník festivalu =
přidat barvu do `rocnikColors` v `tokens.ts` (piny i čipy se kreslí z ní).

## Vydání do Play Store

Tag `mobile-vX.Y.Z` (funguje i na commitu ve větvi před mergem; po mergi i Actions → **Mobile** → *Run workflow*)
→ job `android-release` vyrobí:
- **AAB** (artefakt `ctuapp-release-aab`) – nahrát do Play Console (interní testování → produkce),
- **testovací APK** (artefakt `ctuapp-test-apk`) – varianta „Čtu (DEV)“ `cz.ctuvemeste.app.dev`, instaluje se
  vedle appky z Play Store; push v ní funguje, jen pokud `google-services.json` obsahuje i klienta pro `.dev`.

Před každým vydáním zvýšit `VERSION` a `VERSION_CODE` v `app.config.ts`.

Potřebné GitHub Secrets:

| Secret | Obsah |
|---|---|
| `ANDROID_UPLOAD_KEYSTORE_BASE64` | upload keystore, který používala MAUI appka (`base64 -w0 upload.keystore`) |
| `ANDROID_UPLOAD_STORE_PASSWORD`, `ANDROID_UPLOAD_KEY_ALIAS`, `ANDROID_UPLOAD_KEY_PASSWORD` | hesla a alias klíče |
| `GOOGLE_SERVICES_JSON_BASE64` | `google-services.json` pro `cz.ctuvemeste.app` v base64 |
| `MAPY_API_KEY`, `SENTRY_DSN` | viz proměnné prostředí |
| `SENTRY_AUTH_TOKEN`, `SENTRY_ORG`, `SENTRY_PROJECT` | volitelné, nahrání source map do Sentry |

Lokální release build (podepíše se debug klíčem, jen pro ověření):

```bash
npx expo prebuild --platform android
cd android && SENTRY_DISABLE_AUTO_UPLOAD=true ./gradlew assembleRelease
```

## Známá omezení (vyžadují změnu API – mimo Fázi 1)

- Historie kalendáře (přečtené dny, dny zachráněné kapkou) je jen v telefonu – API ji neukládá.
- Den čtení počítá server v UTC; appka proto o stavu tlačítka „Čtu“ rozhoduje podle lokálního dne,
  ale mezi půlnocí a 1–2 h ráno může server připsat čtení předchozímu dni.
- `DELETE /api/security/delete-data` nemaže `DeviceCredential`; appka po smazání vytvoří novou anonymní identitu.

Podrobnosti a návrh úprav: `docs/MOBILE_EXPO_FOLLOW_UP.md`.
