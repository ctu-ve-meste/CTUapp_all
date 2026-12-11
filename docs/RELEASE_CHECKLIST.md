# Vydání do Google Play: ruční kroky

Kód a konfigurace jsou připravené v PR 4 (`claude/noc-4-google-play`). Níže je seznam věcí, které musí udělat
člověk, protože vyžadují přístup k Play Console, GitHub Secrets, serveru nebo telefonu. Pořadí odpovídá vydání.

Verze v `CtuApp.Mobile/app.config.ts`: `version` **2.1.0**, `versionCode` **17**. Před každým dalším nahráním
`VERSION_CODE` zvyš, protože Play nepřijme stejné ani nižší číslo.

## 1. Backend (před vydáním appky)

- [ ] Mergnout PR v pořadí 1 → 2 → 3 → 4 a nasadit backend přes `deploy.sh`.
- [ ] **Restartovat kontejner `ctu-db`**, aby se projevilo ladění Postgresu z PR 2. Předtím porovnej
      `docker-compose.yml` na serveru s repem, jestli tam nejsou ruční úpravy.
- [ ] Zkontrolovat, že produkce bere connection string z proměnné prostředí. V `appsettings.json` je od PR 3 jen
      zástupná hodnota.
- [ ] **Změnit heslo k databázi.** Původní heslo zůstává ve veřejné historii gitu, takže ho ber jako prozrazené.
- [ ] Po nasazení otevřít `/api/UserStreak` a v Sentry zkontrolovat, že nepřibývají 500.

## 2. GitHub Secrets (repo → Settings → Secrets and variables → Actions)

Workflow `mobile.yml` buildí AAB při tagu `mobile-v*` nebo při ručním spuštění. Bez povinných položek build
skončí chybou, protože se už nepodepíše debug klíčem.

| Secret | Povinné | K čemu |
|---|---|---|
| `ANDROID_UPLOAD_KEYSTORE_BASE64` | ano | upload klíč (keystore v base64) |
| `ANDROID_UPLOAD_STORE_PASSWORD` | ano | heslo keystore |
| `ANDROID_UPLOAD_KEY_ALIAS` | ano | alias klíče |
| `ANDROID_UPLOAD_KEY_PASSWORD` | ano | heslo klíče |
| `GOOGLE_SERVICES_JSON_BASE64` | ano | `google-services.json` z Firebase pro `cz.ctuvemeste.app` (push) |
| `MAPY_API_KEY` | ano | klíč Mapy.com, v developer.mapy.com omezený na appku |
| `SENTRY_DSN` | doporučeno | hlášení pádů, bez něj jen varování |
| `SENTRY_AUTH_TOKEN`, `SENTRY_ORG`, `SENTRY_PROJECT` | volitelné | nahrání source map |

Nic z toho necommituj, ani `google-services.json`, ani keystore. Obojí je v `.gitignore`.
Kontaktní e-mail v appce bere `EXPO_PUBLIC_SUPPORT_EMAIL`, jinak veřejnou adresu spolku. Workflow ho zatím
nepředává, a pokud chceš jinou adresu, musíš ho doplnit.

## 3. Build

- [ ] Spustit workflow `mobile.yml` (tag `mobile-v2.1.0`) a stáhnout artefakt AAB.
- [ ] Gradle se v noci nedal spustit. Ověř proto v logu, že build prošel a že `bundleRelease` bez upload klíče
      opravdu selže (pojistka v `plugins/withReleaseSigning.js`).

## 4. Test na telefonu (interní testování v Play Console)

- [ ] Nahrát AAB do interního testování a nainstalovat z Play.
- [ ] Projít: první spuštění se souhlasem, Seznamku (hlášku „Server odpovídá pomalu“ ověř na úzkém displeji),
      vyhledávání (knihy bez obálky na konci), změnu poličky, „Čtu“ a sérii (kalendář s kapkami), mapu akcí
      (dlaždice Mapy.com, poloha), push oznámení, offline režim a „Smazat moje data“.
- [ ] Zkontrolovat, že telefon nežádá o jiná oprávnění než polohu a oznámení.

## 5. Play Console

- [ ] **Target API:** appka cílí na Android 16 (API 36), což je požadavek Play od 31. 8. 2026.
- [ ] **Reklamní ID:** deklarace „Aplikace nepoužívá reklamní ID“. `AD_ID` je v manifestu zablokované.
- [ ] **Data safety** (musí sedět s `privacy.html`):
  - Identifikátory zařízení nebo jiné ID: **sbírá se**, pro funkce appky, nesdílí se.
  - Aktivita v aplikaci (polička, série, nahlášené knihy): **sbírá se**, pro funkce appky, nesdílí se.
  - Informace o aplikaci a výkonu (pády, diagnostika přes Sentry): **sbírá se** kvůli analytice a opravám.
    Sentry je zpracovatel, ne „sdílení“. Totéž platí pro zálohy v Cloudflare R2.
  - Poloha: navrhuji **nesbírá se**. GPS zůstává v telefonu, ale Mapy.com z požadavků na dlaždice vidí, jakou
    oblast si uživatel prohlíží, což může být okolí jeho polohy. **Rozhodni ty**, případně uveď přibližnou polohu.
  - Šifrování při přenosu: ano. Uživatel může požádat o smazání: ano, v appce i e-mailem.
  - Osobní údaje (jméno, e-mail, kontakty, fotky): ne.
- [ ] **Oprávnění polohy:** jen „při používání aplikace“, poloha na pozadí je zablokovaná.
- [ ] **Zásady ochrany soukromí:** nahrát aktualizovaný text z `privacy.html` na
      `https://www.ctuvemeste.cz/app/privacy-policy` a vyřešit značky `TODO Tobiáš` (datum, region Sentry,
      umístění serveru a záloh, region R2, `BACKUP_KEEP_DAYS`) a právní základ chybových hlášení (souhlas, nebo
      oprávněný zájem).
- [ ] Vydání postupně (staged rollout), například 20 %, a sledovat Sentry.

## 6. Sentry

- [ ] Project settings → Security & Privacy: zapnout „Prevent storing of IP addresses“ a Data scrubber.
- [ ] Nastavit dobu uchování dat a doplnit ji do `privacy.html`.
- [ ] Ověřit region organizace (EU), protože zásady to tvrdí.
