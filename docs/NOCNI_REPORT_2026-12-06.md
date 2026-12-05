# Noční report 2026-12-06

Za noc vznikly 4 PR do `master`. Nic jsem nemergoval ani nenasadil a issues jsem nekomentoval.
**Merguj v pořadí 1 → 2 → 3 → 4.** Lokálně jsem ověřil, že spojení všech čtyř větví nemá konflikty a build i testy
projdou.

## Co je opravené

### PR 1: nahlášené chyby ([#8](https://github.com/ctu-ve-meste/CTUapp_all/pull/8))
- **Hláška „Server odpovídá pomalu“ mimo střed:** loader (`SpinesLoader`) se smrštil na šířku obsahu a text přetekl
  doprava. Teď se roztáhne na šířku rodiče a text je zalomený a vycentrovaný. Loadery v řádcích Poličky nemají text
  vůbec. Toasty a bannery (`DialogHost`) jsem prošel a chybu nemají.
  ⚠️ Na webu se chyba neprojevila, takže oprava je **na Androidu neověřená**. Zkontroluj ji na telefonu.
- **Knihy bez obálky na konec:** řazení dělá server (`CoverAvailability`), aby se netřídilo jen 30 vrácených knih.
  Pořadí je: známá obálka, pak neznámo, pak známo, že chybí. Pomáhá to i staré appce, protože API se nezměnilo.
  Navíc se v hledání escapují `%` a `_`.

### PR 2: issue #2, pomalé endpointy ([#9](https://github.com/ctu-ve-meste/CTUapp_all/pull/9), Refs #2)
- Akce a filtry se cachují v paměti a cache se maže při úpravě.
- Obrázky akcí jdou přes `PhysicalFile` s `Cache-Control` na 1 den.
- Sentry tracing má výchozí vzorkování 20 % (`SENTRY_TRACES_SAMPLE_RATE`).
- Postgres v `docker-compose.yml` má víc paměti (`shared_buffers` a další). **Vyžaduje to restart DB.**
- Issue nezavírám. Pomalý disk je infrastruktura a výsledek ověř v Sentry po nasazení.

### PR 3: audit a STREAK / FREEZE ([#10](https://github.com/ctu-ve-meste/CTUapp_all/pull/10))
Chyby ve sérii, které jsem opravil:
1. **Den čtení se počítal v UTC.** Čtení mezi 00:00 a 01:00 (v létě do 02:00) pražského času se započítalo do
   včerejška. Teď se den počítá v Europe/Prague, včetně přechodu na letní a zimní čas.
2. **Noční job běžel ve 23:05 UTC** a strhával kapku dřív, než pražský den skončil. Teď běží v 00:05 Prague time.
3. **Kapka se strhávala dvakrát.** Noční job ubral kapku, ale datum posledního čtení nechal, takže další „Čtu“ za
   stejné dny strhlo znovu. Teď se stav počítá jen z data posledního čtení a job posílá jen oznámení.
4. **Souběh:** dvě rychlá klepnutí na „Čtu“ mohla zapsat dvakrát. Zápis teď drží zámek na zařízení.
5. **Kalendář v appce** nevykresloval zmrazené dny.

Ostatní opravy z auditu:
- „Smazat moje data“ maže i přihlašovací záznam zařízení. Ověřil jsem, že to nerozbije starou appku.
- Limity požadavků platí pro každou IP zvlášť. Dřív jich 20 registrací za 10 minut sdílela celá appka.
- Sentry v backendu i v appce dostává jen otisk Device ID. Vyhledávací dotazy se z URL v hlášeních mažou.
- Device ID není v logu adminu.
- Chybějící Device ID vrací 401 místo 500. Neexistující kniha v „Chci číst“ vrací 404 místo 500.
- Heslo k DB je z `appsettings.json` pryč. Kontaktní e-mail v appce je veřejná adresa spolku nebo proměnná
  prostředí.
- `admin.html` se přihlašuje přes `/api/admin/login` a nevkládá HTML z odpovědí.
- Vznikl testovací projekt `CtuApp.Backend.Tests` se 49 testy. Pokrývá půlnoc, letní a zimní čas, víc zápisů za
  den, mezery 1 až 3 dny, 50. den a souběh na skutečném Postgresu. CI pouští `dotnet test`.

Změny chování popsané v PR 3:
- Oznámení o spotřebované kapce chodí každou noc, kdy se kapka použije.
- Když série padne, kapky klesnou na 0.
- Uživatel, kterému starý job kapku už strhl, ji při nasazení může jednorázově ztratit ještě jednou.

### PR 4: příprava na Google Play ([#11](https://github.com/ctu-ve-meste/CTUapp_all/pull/11))
- `version` 2.0.1, `versionCode` 16, target SDK 36 (požadavek Play od 31. 8. 2026), compileSdk 37, minSdk 24.
- Zablokovaná nepotřebná oprávnění: `AD_ID`, poloha na pozadí, přesné budíky, kamera, stav telefonu, média.
  Výsledný manifest jsem ověřil přes `expo prebuild`. Zůstává internet, stav sítě, poloha, oznámení a
  spouštění po restartu.
- Release AAB bez upload klíče teď selže. Dřív se tiše podepsal debug klíčem. Bez `GOOGLE_SERVICES_JSON_BASE64`
  a `MAPY_API_KEY` CI release nepustí. Bez Sentry DSN jen varuje.
- `privacy.html` odpovídá tomu, co appka sbírá: Mapy.com místo Google Maps, seznamka jen v telefonu, Device ID
  místo „JWT tokenu“, Sentry jen s otiskem ID, zálohy v Cloudflare R2, obrázky akcí z cizích webů a co přesně
  maže „Smazat moje data“. Nejistá fakta mají značku
  `TODO Tobiáš`.
- `docs/RELEASE_CHECKLIST.md` obsahuje ruční kroky, secrets a vyplnění Data safety.
- `eas.json` jsem **nepřidal**. Build jde přes GitHub Actions (`mobile.yml`) a ne přes EAS, takže by byl mrtvý
  soubor. Konfigurace je v `app.config.ts`.

## Nalezeno, ale neopraveno (sporné nebo riskantní)
- **`X-Forwarded-For` se věří od kohokoli** a backend poslouchá na `0.0.0.0:5000`. Rate limit jde obejít
  podvrženou hlavičkou. Topologii proxy na serveru neznám. Doporučuji bind na `127.0.0.1` nebo `KnownProxies`.
- **Index `user_streaks.DeviceId` není unikátní.** Migrace na unikátní by spadla, kdyby v DB byly duplicity.
  Zámek v PR 3 nové duplicity brání. Nejdřív na serveru ověř
  `SELECT "DeviceId", count(*) FROM user_streaks GROUP BY 1 HAVING count(*) > 1;`.
- **`RegisterToken`** umí přepsat FCM token cizího zařízení. Riziko je malé, protože token je tajný.
- **Offline „Čtu“ se neodešle později.** Chtělo by to posílat datum z klienta, což je změna API a otevírá to
  podvádění.
- **Zařízení mimo pražské časové pásmo** se počítají podle pražského dne.
- **Počet kapek nemá strop.** To je herní rozhodnutí.
- **Večerní připomínka** se naplánuje jen při otevření appky, takže když appku pár dní neotevřeš, nepřijde.
- **Vyhledávání** načítá všechny shody do paměti a teprve pak řadí. Při velkém katalogu je to pomalé, ale řešení
  potřebuje fulltext index a migraci.
- `synchronous_commit=off` by Postgresu na pomalém disku pomohl, ale za cenu ztráty posledních zápisů při pádu.
  Nechávám to na tobě.
- **Dependabot hlásí 8 zranitelností** (1 critical, 2 high), všechny v `CtuApp.Mobile/package-lock.json`: `cross-spawn`,
  `glob` a `minimatch`. Podle `npm ls` patří k nástrojům, které běží při buildu: Expo CLI, `@expo/image-utils` a
  Sentry bundler plugin. Do JS bundlu appky by se dostat neměly, ale ověřil jsem to jen podle stromu závislostí.
  Dependabot PR [#7](https://github.com/ctu-ve-meste/CTUapp_all/pull/7) zvedá `cross-spawn` na 7.1.2, a tím řeší
  critical a obě high. `glob` a `minimatch` zůstanou, protože je drží Expo a Sentry. Do svých PR jsem závislosti
  nemíchal.
- **Právní základ chybových hlášení (Sentry):** původní zásady uváděly souhlas a kód hlášení posílá až po souhlasu
  při prvním spuštění. Souhlas jsem v zásadách nechal, ale samostatně hlášení vypnout nejde. Je to tvoje rozhodnutí,
  v `privacy.html` je u toho TODO.
- **V zásadách chyběly zálohy v Cloudflare R2 a obrázky akcí z cizích webů.** Doplnil jsem je, region R2 ověř.

## Co musí udělat Tobiáš
1. **Změnit heslo k databázi.** Staré je ve veřejné historii gitu. Ve veřejné historii je i dřívější osobní
   kontaktní e-mail, ten jde odstranit jen přepsáním historie.
2. Mergnout PR 1 → 4, nasadit backend a **restartovat `ctu-db`**. Předtím porovnej `docker-compose.yml` na serveru.
3. Ověřit, že produkce bere connection string z prostředí.
4. Doplnit GitHub Secrets a projít `docs/RELEASE_CHECKLIST.md`, včetně Data safety a deklarace reklamního ID.
5. Nahrát nový text zásad na web a vyřešit značky `TODO Tobiáš`.
6. V Sentry vypnout ukládání IP adres, nastavit retenci a ověřit EU region.
7. Smoke test na telefonu: hláška o pomalém serveru, série přes půlnoc, smazání dat.
8. Po nasazení podle dřívější dokumentace uklidit staré soubory `*.notfound` v `wwwroot/covers`, pokud ještě
   existují.

## Co se nedalo spustit
- **Gradle, Android build, emulátor a telefon.** AAB build ani vzhled na Androidu nejsou ověřené. `expo prebuild`
  a manifest ověřené jsou.
- Play Console a nastavení Sentry, kam nemám přístup.

V CI se u PR nespouští job `android-release`, takže CI neověřilo ani pojistku podpisu, ani kontrolu secrets.

Prošlo: `npm run typecheck`, `npm run lint` a `npm test` v mobilu, `dotnet build` a `dotnet test` v backendu,
integrační testy proti lokálnímu Postgresu 16 a CI na PR 1 až 3.
