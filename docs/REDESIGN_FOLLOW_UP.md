# Redesign 2027 – návrhy navazujících změn

Dokument shrnuje funkce a oblasti, které se během redesignu aplikace (větev `redesign/ctuapp-2027`)
ukázaly jako kandidáti na odstranění, změnu nebo zlepšení. **Žádná z těchto změn není implementovaná.**
Redesign zachoval veškeré stávající chování; o každém bodu rozhodne vlastník projektu.

- Vznik: 2026-11-23, při redesignu a testování na emulátorech Pixel 2 a Pixel 7 (Android 16, API 36) proti produkčnímu API.
- Cesty k souborům jsou relativní ke kořeni repozitáře; aplikace = `CTU_App/MauiApp1/MauiApp1/`, backend = `CtuApp.Backend/`.

## Přehled

| # | Oblast | Typ | Priorita | Stav |
|---|---|---|---|---|
| 1 | Akce bez povolené polohy nic nenačtou | změna chování | střední | čeká na schválení |
| 2 | JWT token v e-mailu podpory | **bezpečnost** | **vysoká** | čeká na schválení |
| 3 | „Odstranit z poličky“ schované v Pickeru stavů | UX | nízká | čeká na schválení |
| 4 | Historie kalendáře jen v telefonu | data / backend | střední | čeká na schválení |
| 5 | Smazání dat ukončí aplikaci | UX / úplnost mazání | střední | čeká na schválení |
| 6 | Den přečtení počítá server v UTC | chyba logiky | střední | čeká na schválení |
| 7 | Vypršení hledání se uživateli neukáže | UX / backend | střední | čeká na schválení |
| 8 | Mapa se při každém návratu vrací na výchozí pohled | UX | nízká | čeká na schválení |
| 9 | E-mail podpory na gmail.com | značka / provoz | nízká | čeká na schválení |
| 10 | Nepoužívaný kód a zastaralé odkazy | úklid | nízká | čeká na schválení |

---

## 1. Akce bez povolené polohy nic nenačtou

- **Současné chování:** `MapPage.OnAppearing` nejdřív žádá oprávnění k poloze. Když ho uživatel nepovolí,
  metoda skončí (`return`) a nenačtou se akce, piny, filtry z databáze ani nový seznam akcí. Obrazovka zůstane
  prázdná a dotaz na oprávnění se opakuje při každém návratu na záložku.
- **Navrhovaná změna:** načítat akce a filtry vždy; poloha by ovlivnila jen zobrazení „moje poloha“ na mapě.
  Při zamítnutí zobrazit nenápadnou informaci s odkazem do nastavení oprávnění.
- **Důvod:** seznam akcí a jejich detail polohu uživatele vůbec nepotřebují; dnes je funkce nedostupná
  pro každého, kdo polohu nechce sdílet.
- **Dopady / rizika:** nízká; změna se týká jen `MapPage.xaml.cs`. Je potřeba ošetřit `IsShowingUser`
  bez oprávnění (na Androidu jinak může vyhodit výjimku).
- **Stav:** čeká na schválení.

## 2. JWT token v e-mailu podpory (bezpečnost)

- **Současné chování:** „Kontaktovat podporu“ (`SettingsPage.xaml.cs`, `OnContactTapped`) vkládá do těla
  e-mailu řádek `Device JWT:` s celým přístupovým tokenem zařízení.
  Token platí **30 dní** (`CtuApp.Backend/Controllers/AuthController.cs`, `AddDays(30)`).
- **Navrhovaná změna:** z e-mailu token odstranit; ponechat jen Device ID (pseudonym), verzi aplikace a
  verzi systému. Podpora dohledává podle Device ID.
- **Důvod:** JWT je přihlašovací údaj typu bearer. Kdo ho má, může jménem zařízení volat API: číst a měnit
  poličku, zapisovat streak, registrovat FCM token a **smazat všechna data zařízení**
  (`DELETE /api/Security/delete-data`). E-mail prochází poštovními servery, zůstává ve schránce a může být
  přeposlán. Tokeny nelze jednotlivě odvolat (bezstavové JWT) – jen rotací `Jwt:Key` pro všechny uživatele.
- **Dopady / rizika:** změna jednoho řádku v aplikaci, bez dopadu na backend. Tokeny, které už v e-mailech
  jsou, vyprší nejpozději do 30 dní od vydání. Případná okamžitá rotace `Jwt:Key` by odhlásila všechna
  zařízení – před ní je nutné ověřit, že aplikace po chybě 401 umí znovu získat token (neověřeno).
- **Stav:** čeká na schválení.

## 3. „Odstranit z poličky“ schované v Pickeru stavů

- **Současné chování:** v Poličce je u každé knihy výběr stavu (Picker) s položkami „Chci číst“,
  „Právě čtu“, „Přečteno“ a „Odstranit z poličky“. Odstranění se potvrzuje dialogem.
  V detailu knihy se odebírá opětovným ťuknutím na aktivní stav (ActionSheet).
- **Navrhovaná změna:** odstranění oddělit od změny stavu – např. samostatná akce (ikona koše, swipe na
  kartě nebo položka v kontextové nabídce) a v Pickeru ponechat jen tři stavy.
- **Důvod:** destruktivní akce mezi běžnými volbami je snadno přehlédnutelná i omylem vybratelná; dva různé
  způsoby odebrání (Polička vs. detail) jsou nekonzistentní.
- **Dopady / rizika:** úprava `MojeKnihyPage` (a případně `BookDetailPage`); logika volání API
  (`RemoveFromTbrAsync`) zůstává.
- **Stav:** čeká na schválení.

## 4. Historie kalendáře jen v telefonu

- **Současné chování:** přečtené a „zachráněné“ dny (`readDays`, `freezedDays`) jsou uložené jen v
  `Preferences` telefonu. Server drží pouze aktuální streak, počet kapek a poslední den čtení.
- **Navrhovaná změna:** ukládat historii dní na server (nová tabulka nebo pole) a kalendář z ní načítat.
- **Důvod:** po přeinstalaci, vymazání dat nebo na novém telefonu se kalendář vyprázdní, i když streak na
  serveru trvá – uživatel vidí rozpor.
- **Dopady / rizika:** změna backendu (migrace DB, endpoint) i aplikace; je potřeba rozhodnout, co s
  dosavadní lokální historií (jednorázový upload). Rozsahem nejpracnější bod.
- **Stav:** čeká na schválení.

## 5. Smazání dat ukončí aplikaci (a nemaže vše)

- **Současné chování:** „Smazat má data ze serveru“ zavolá `DELETE /api/Security/delete-data`, poté
  `Preferences.Clear()` a `Application.Quit()` – aplikace se zavře.
  Při testech se ukázalo, že endpoint maže `user_books`, `user_streaks`, `DeviceTokens` a `ReportedBooks`,
  ale **ne `DeviceCredentials`** (registrace zařízení), a aplikace nemaže `SecureStorage`
  (ID a tajný klíč zařízení zůstávají).
- **Navrhovaná změna:** po smazání vrátit uživatele na obrazovku souhlasu místo ukončení aplikace;
  na serveru mazat i `DeviceCredentials` a v aplikaci vyčistit `SecureStorage`.
- **Důvod:** ukončení aplikace působí jako pád; neúplné mazání neodpovídá textu „smaže má data“.
- **Dopady / rizika:** po úplném smazání se zařízení při dalším spuštění zaregistruje jako nové (nové
  Device ID) – to je žádoucí. Změna backendu i aplikace.
- **Stav:** čeká na schválení.

## 6. Den přečtení počítá server v UTC

- **Současné chování:** `UserStreakController` počítá „dnes“ jako `DateTime.UtcNow.Date`
  (`CtuApp.Backend/Controllers/UserStreakController.cs`). Aplikace porovnává s místním datem.
  Při testu 23. 11. mezi 00:00 a 01:00 SEČ tlačítko po přečtení ukazovalo „Přečteno!“, ale oheň dne dál
  hořel („Oheň dohoří o půlnoci“); po 01:00 se stav srovnal.
- **Navrhovaná změna:** počítat den čtení v časové zóně uživatele (např. aplikace pošle své místní datum
  nebo offset, případně server pracuje v `Europe/Prague`).
- **Důvod:** mezi půlnocí a 01:00 (v létě 02:00) se čtení připíše předchozímu dni; čtení večer a krátce
  po půlnoci se může započítat jako jeden den a zbytečně spálit kapku nebo přerušit streak.
- **Dopady / rizika:** změna backendu (a případně API); u existujících záznamů může jednorázově dojít
  k posunu o den. Doporučeno otestovat na hranici dne a při přechodu letní/zimní čas.
- **Stav:** čeká na schválení.

## 7. Vypršení hledání se uživateli neukáže

- **Současné chování:** hledání v databázi knih (`MojeKnihyPage`, `BookApiService.SearchBooksAsync`) používá
  HTTP klienta s 10s timeoutem. U některých dotazů (při testu „Harry Potter“, „Maly princ“) server
  nestihl odpovědět; výjimka `TaskCanceledException` je v aplikaci tiše zachycena, takže se nezobrazí
  výsledky ani hláška. Uživatel nevidí, že hledání selhalo.
- **Navrhovaná změna:** při vypršení zobrazit hlášku („Hledání trvá příliš dlouho, zkus to znovu“) a
  indikátor průběhu; na serveru prověřit, proč je hledání pomalé (pravděpodobně dotazy na externí
  katalogy), případně je zrychlit nebo cachovat.
- **Důvod:** tiché selhání působí jako „kniha neexistuje“ a vede k zbytečnému nahlašování chybějících knih.
- **Dopady / rizika:** úprava aplikace je malá; zrychlení backendu může být náročnější.
- **Stav:** čeká na schválení.

## 8. Mapa se při každém návratu vrací na výchozí pohled

- **Současné chování:** `MapPage.OnAppearing` při každém zobrazení znovu stáhne akce a posune mapu na
  výchozí výřez (střed ČR, poloměr 300 km). Uživatel, který si mapu přiblížil a přepnul na jinou záložku
  (nebo do Nastavení), ji po návratu najde oddálenou.
- **Navrhovaná změna:** výchozí výřez nastavit jen při prvním načtení (nebo ho přizpůsobit pinům) a jinak
  zachovat poslední pohled; data obnovovat na pozadí.
- **Důvod:** plynulejší práce s mapou; méně zbytečných síťových dotazů.
- **Dopady / rizika:** nízká; změna v `MapPage.xaml.cs`.
- **Stav:** čeká na schválení.

## 9. E-mail podpory na gmail.com

- **Současné chování:** Nastavení nabízí kontakt `ctuvemeste.cz@gmail.com`.
- **Navrhovaná změna:** použít adresu na doméně spolku (`…@ctuvemeste.cz`), ideálně stejnou jako na webu.
- **Důvod:** pravidla webu (`web/CLAUDE.md`) uvádějí, že se veřejně používají jen adresy na doméně spolku;
  adresa na gmail.com působí méně důvěryhodně.
- **Dopady / rizika:** změna textu a adresy v `SettingsPage.xaml` a `.xaml.cs`; je potřeba ověřit, že
  nová schránka existuje a je hlídaná.
- **Stav:** čeká na schválení.

## 10. Nepoužívaný kód a zastaralé odkazy

- **Současné chování** (vše bylo nepoužívané už před redesignem; redesign to záměrně neodstranil):
  - `BookApiService.GetBookDetailAsync` a `BookApiService.IsInTbrAsync` – žádná stránka je nevolá.
  - `ThemeService.ThemeChanged` – událost, na kterou nic neodebírá.
  - `MainPage` – v konstruktoru se spouští druhý 30s časovač, který se nikdy nezastaví
    (vedle `_fireTimer`, který se správně spouští/zastavuje při zobrazení stránky).
  - Fonty `OpenSans-Regular.ttf` a `OpenSans-Semibold.ttf` – registrované, nikde nepoužité.
  - `Resources/Images/next_month.svg` a `previous_month.svg` – nepoužité.
  - `CtuApp.csproj` – odkazy na neexistující soubory `dotnet_bot.png` (`MauiImage Update`) a
    `Platforms/Android/Resources/drawable/notif_icon.png` (`AndroidResource Update`; skutečná ikona je
    `notif_small_icon.png`).
  - `Platforms/iOS` a iOS větev v `App.xaml.cs` – projekt cílí jen na Android, iOS kód se nekompiluje
    (a iOS `ClusterPinBitmapFactory` používá jinou barvu než Android).
- **Navrhovaná změna:** odstranit nepoužitý kód a zastaralé odkazy; u iOS rozhodnout, zda se plánuje
  (pak ho udržovat a sjednotit), nebo ho odstranit.
- **Důvod:** menší a přehlednější kód, menší APK (fonty), žádné matoucí odkazy; neustále běžící časovač
  zbytečně překresluje stránku i na pozadí.
- **Dopady / rizika:** nízká; před smazáním ověřit grepem a buildem. U iOS jde o rozhodnutí o budoucnosti
  platformy.
- **Stav:** čeká na schválení.

---

## Otázky vlastníka k prověření (zapsáno 2026-11-23)

Podněty vlastníka projektu po prohlédnutí redesignu. **Zatím se neřeší ani neimplementují**; u každého je
jen krátká poznámka o současném stavu kódu jako podklad pro rozhodnutí.

### O1. Rychlost načtení kalendáře v Deníku

- **Otázka:** Kalendář se dřív načítal delší dobu – jak je to teď?
- **Současný stav (poznámka):** logika načítání se redesignem nezměnila. `MainPage.OnAppearing` nejdřív
  čeká na kontrolu oprávnění k notifikacím a připojení, pak na `PullUserStreakAsync()` (síťové volání,
  timeout až 10 s) a teprve potom vykreslí číslo streaku a dny v kalendáři. Do té doby je mřížka prázdná.
  Při testech na emulátorech se Deník z čistého startu (včetně registrace zařízení) načetl zhruba do
  10–12 s; přesně měřeno nebylo.
- **Možný směr (k rozhodnutí):** vykreslit kalendář a streak okamžitě z dat uložených v telefonu a po
  odpovědi serveru je jen aktualizovat; případně indikátor načítání.
- **Stav:** k prověření, čeká na rozhodnutí.

### O2. Jsou na mapě potřeba shlukovací kolečka s počtem akcí?

- **Otázka:** Kolečka s číslem byla přidána kvůli zasekávání mapy po přidání akcí Týdne knihoven.
  Je to nutné, nebo by teď mapa fungovala i bez nich?
- **Současný stav (poznámka):** shlukování je beze změny (mřížka 14 × 14 přes viditelný výřez,
  vypíná se při přiblížení pod ~0,05° zeměpisné šířky, ťuknutí přiblíží). Redesign změnil jen vzhled
  (černý kruh se žlutým okrajem). Navíc se vykreslují jen piny ve viditelném výřezu (s 500ms prodlevou).
  Při testech bylo zapnutých nejvýš ~38 akcí (ročníky 1–3); s filtry Týdne knihoven netestováno.
- **Možný směr (k rozhodnutí):** změřit plynulost mapy se všemi filtry zapnutými (nejhorší případ)
  s shlukováním i bez něj na slabším zařízení; podle výsledku shlukování ponechat, zjemnit (např. až od
  určitého počtu pinů) nebo vypnout.
- **Stav:** k prověření, čeká na rozhodnutí.

### O3. Je změna barvy ročníku připravena na jedno místo?

- **Otázka:** Až bude příští rok jiná barva ročníku, stačí jen změnit žlutou na jinou barvu?
- **Současný stav (poznámka):** většinou ano – barva akcentu je centrálně v
  `Resources/Styles/Colors.xaml` (klíče `Accent`, `AccentInkDark`, `AccentEdgeDark`, barvy ročníků
  `Rocnik1`–`Rocnik4`). Napevno je ale ještě na těchto místech:
  - `Platforms/Android/ClusterPinBitmapFactory.cs` – okraj shlukovacích koleček,
  - `BookDatingPage.xaml.cs` – průsvitný podklad razítka „CHCI ČÍST.“ (`#40FFE95A`),
  - `Platforms/Android/Resources/values/colors.xml` – `notif_accent` (barva notifikací),
  - `Resources/Images/pin_4.svg` – pin ročníku 2027,
  - `Resources/Images/logo_full_*.svg` – štítek „4. ročník“ v oficiálním logu (logo se při novém ročníku
    mění celé, převzít z webu `docs/brand/logo/`).
  Nový ročník navíc znamená přidat barvu `Rocnik5`, pin `pin_5.svg` a rozhodnout o filtru ročníku na mapě
  (dnes jsou v aplikaci napevno chipy 1.–3. ročník + filtry z databáze).
  Pozor: žlutá je zvolená i kvůli kontrastu (černý text na žluté); u tmavší barvy ročníku je potřeba
  ověřit čitelnost černého textu na ní.
- **Možný směr (k rozhodnutí):** odstranit napevno zapsané hodnoty (číst z `Colors.xaml` / jednoho
  místa), sepsat krátký postup „nový ročník“, případně brát barvu ročníku ze serveru stejně jako web
  (`src/content/rocniky/<rok>.yaml`).
- **Stav:** k prověření, čeká na rozhodnutí.

### O4. Je aplikace po redesignu optimalizovaná lépe, nebo hůře?

- **Otázka:** Je to optimalizované lépe než předtím? Možná další věc k vyřešení.
- **Současný stav (poznámka):** výkon se **neměřil** (ani před, ani po). Kvalitativně:
  - lépe: ikony jsou vektorové (bez tónování bitmap a jejich obnovování po změně motivu), odstraněno
    27 nepoužívaných obrázků (jen ~86 KB, vliv malý), opravené odběry změny motivu (neunikají), karty
    Seznamky se nevykreslují přes sebe;
  - podobně: logika načítání dat, kalendář (42 buněk), shlukování mapy a karty Seznamky jsou stejné;
  - potenciálně hůře: nové fonty Merriweather (3 řezy ≈ 3 MB místo 2 ≈ 2 MB), pás „doutnáku“ se
    překresluje každých 30 s (`GraphicsView`), sdílená šablona přidává každé záložce pár prvků;
  - beze změny zůstal druhý, nikdy nezastavený 30s časovač v Deníku (viz bod 10).
- **Možný směr (k rozhodnutí):** změřit start aplikace (`adb shell am start -W`), plynulost přepínání
  záložek a mapy a velikost APK na `master` vs. `redesign/ctuapp-2027` (Debug i Release), a podle čísel
  rozhodnout o optimalizacích.
- **Stav:** k prověření, čeká na rozhodnutí.

### O5. Build pro iOS přes GitHub Actions

- **Otázka:** Šlo by přes GitHub Actions udělat build i pro iOS? Když jde udělat build Mac aplikace,
  proč by nešel pro iOS?
- **Současný stav (poznámka):**
  - Projekt dnes cílí **jen na Android** (`<TargetFrameworks>net9.0-android36.0</TargetFrameworks>`).
    Složky `Platforms/iOS` a `Platforms/MacCatalyst` existují, ale nekompilují se; iOS kód je jen
    šablona a není udržovaný (např. jiná barva shlukovacích koleček, chybí věci přidané redesignem).
  - Build pro iOS (i Mac Catalyst) vyžaduje macOS s Xcode – na Windows ho nejde udělat samostatně.
    GitHub Actions nabízí runnery `macos-*`, takže technicky to **jde** stejně jako u Mac aplikace;
    rozdíl je hlavně v podepisování a distribuci na telefon.
- **Co by bylo potřeba (k rozhodnutí):**
  - Apple Developer účet (placený), App ID, podpisový certifikát a provisioning profil uložené jako
    GitHub secrets; distribuce přes TestFlight / App Store.
  - Přidat `net9.0-ios` do `TargetFrameworks` a dotáhnout iOS část: `GoogleService-Info.plist` pro
    Firebase/push (APNs), oprávnění v `Info.plist` (poloha, notifikace), ověřit pluginy (Firebase,
    lokální notifikace, Sentry) na iOS.
  - Mapy: na iOS používá MAUI Apple Maps – vlastní černobílý styl mapy (`map_style*.json`, Google Maps)
    tam neplatí, vzhled mapy by se lišil.
  - Otestovat na iOS simulátoru / zařízení (redesign byl testován jen na Androidu).
  - macOS minuty na GitHub Actions jsou u soukromých repozitářů výrazně dražší než Linux/Windows.
- **Stav:** k prověření, čeká na rozhodnutí.

### O6. Buildy přes GitHub Actions, nebo dál z Visual Studia?

- **Otázka:** Je lepší dělat buildy přes GitHub Actions, nebo zůstat u Visual Studia (Archive a balíček)?
- **Současný stav (poznámka):** v repozitáři zatím žádné workflow (`.github/workflows`) není; podepisování
  není v `CtuApp.csproj`, takže release build a podpis se dělají ručně ve Visual Studiu
  (`AndroidPackageFormat` = `apk`, verze `1.13` / `14` se mění ručně v csproj).
- **Výhody CI (GitHub Actions):** opakovatelný build ze stejného commitu na čistém stroji, podpisový
  klíč a secrets jen v GitHub secrets (ne na osobním PC), automatický build při tagu/PR, uložené
  artefakty (APK/AAB) a log, možnost automatického nahrání do Google Play (interní testování) a později
  i iOS (viz O5).
- **Nevýhody / rizika:** jednorázová práce s nastavením; secrets, které jsou dnes jen lokálně a v
  `.gitignore` (`Secrets.cs`, `secrets.xml`, `google-services.json`, podpisový keystore), by se musely
  bezpečně předávat přes GitHub secrets; instalace MAUI workloadu prodlužuje build; minuty runnerů.
- **Možný směr (k rozhodnutí):** kombinace – Visual Studio dál pro vývoj a ladění na emulátoru,
  GitHub Actions pro release build (podepsaný balíček) a kontrolu, že se větev/PR dá sestavit.
  Ověřit také formát balíčku pro Google Play (pro nové aplikace Play vyžaduje AAB; u stávající
  aplikace zkontrolovat požadavky v Play Console).
- **Stav:** k prověření, čeká na rozhodnutí.

### O7. Přejít z Google Maps na Mapy.com?

- **Otázka:** Nepřejít na Mapy.com? Nebudou hezčí? Mají také free tarify, ale není jasný rozdíl.
  A nemá spolek přes Google for Nonprofits (Workspace) větší free tarify u Google Maps?
- **Současný stav (poznámka):** záložka Akce používá `Microsoft.Maui.Controls.Maps`, což je na Androidu
  nativní Google Maps SDK. Klíč je v lokálním `secrets.xml`. Redesign přidal vlastní černobílý styl mapy
  (`Platforms/Android/Assets/map_style*.json`) a piny v barvách ročníků. Na mapě běží shlukování pinů a
  bottom sheet s detailem. „Navigovat k akci“ otevírá externí mapovou aplikaci.
- **Mapy.com (Seznam):**
  - **Ceny** (ověřeno 2026-11-23 na developer.mapy.com, před rozhodnutím znovu zkontrolovat):
    - tarif **Basic** má 250 000 kreditů měsíčně zdarma, nad limit 1,60 Kč za 1 000 kreditů;
    - **zvýhodněný („Extended“) tarif** má 10 000 000 kreditů měsíčně zdarma pro veřejně dostupné
      bezplatné projekty a žádá se čestným prohlášením. Aplikace spolku by sem pravděpodobně spadala.
    - Bez zapnuté placené spotřeby se API po vyčerpání kreditů do konce měsíce zastaví.
  - **Technicky:** Mapy.com nemají nativní komponentu pro .NET MAUI. Šlo by to přes dlaždice z REST API
    v jiné mapové komponentě (např. open-source Mapsui) nebo přes WebView s webovou mapou.
    To znamená **přepsat mapovou část**: piny, shlukování, polohu uživatele, propojení s bottom sheetem
    a seznamem akcí.
  - **Vzhled:** podrobnější česká mapová data (turistické trasy, místní názvy). Vlastní černobílý styl
    jako u Google ale nejspíš nebude, protože Mapy.com nabízí své předdefinované styly. Rozsah úprav
    vzhledu je potřeba ověřit.
  - **Podmínky:** povinná atribuce (logo/copyright Mapy.com na mapě). Kolik kreditů stojí jedna
    dlaždice a typické používání mapy, je třeba spočítat cenovou kalkulačkou.
- **Google Maps – náklady dnes:**
  - Podle dokumentace se Maps SDK for Android účtuje podle využití (SKU „Mobile Native Dynamic Maps“).
    Některé jazykové verze stránky ale uvádějí, že mobilní použití je bez limitu, a zdroje si odporují
    v tom, zda je zdarma.
  - **Skutečné náklady nejspolehlivěji ukáže billing report projektu v Google Cloud Console**, kde je
    klíč aplikace. Doporučeno zkontrolovat jako první krok.
- **Google for Nonprofits:**
  - Ověřené organizace v programu Google for Nonprofits mohou požádat o kredity na Google Maps Platform
    (uvádí se od 250 USD měsíčně).
  - Podmínky: administrátorský přístup k fakturačnímu účtu, souhlas s podmínkami Google Maps Platform,
    dostupnost v dané zemi. Žádost schvaluje Google, uvádí se do 3 pracovních dnů.
  - Jde o samostatný program vedle Workspace pro neziskovky. Zda ho spolek už má nebo může získat,
    je potřeba ověřit v jeho účtu Google for Nonprofits.
- **Možný směr (k rozhodnutí):**
  1. Zkontrolovat billing report Google Cloud. Pokud jsou náklady nulové nebo zanedbatelné, finanční
     důvod k přechodu odpadá.
  2. Případně požádat o kredity přes Google for Nonprofits.
  3. Pokud je hlavním důvodem vzhled nebo česká data, udělat malý prototyp mapy s Mapy.com (např. Mapsui
     a dlaždice Mapy.com) a porovnat ho vizuálně i výkonově se stávající mapou. Teprve potom rozhodnout
     o přepisu.
- **Zdroje:**
  - [Mapy.com – ceník](https://developer.mapy.com/pricing/)
  - [Mapy.com – kalkulačka](https://developer.mapy.com/pricing/price-calculator)
  - [Mapy.com – podmínky](https://developer.mapy.com/terms-and-conditions/)
  - [Google – Maps SDK for Android usage and billing](https://developers.google.com/maps/documentation/android-sdk/usage-and-billing)
  - [Google – programy pro neziskovky a další](https://developers.google.com/maps/billing-and-pricing/public-programs)
  - [Google for Nonprofits – Google Maps Platform credits](https://support.google.com/nonprofits/topic/16220109)
- **Stav:** k prověření, čeká na rozhodnutí.

### O8. Je repozitář připravený na zveřejnění (public) a má to smysl?

- **Otázka:** Je aplikace připravená na to, aby byl repozitář veřejný? A má to vůbec smysl? Minimálně do
  CV se to hodí.
- **Současný stav (poznámka): v tomto stavu NENÍ připravený.** U veřejného repozitáře je vidět i
  **celá historie** (58 commitů), ne jen aktuální soubory. Kontrola 2026-11-23 (jen názvy souborů,
  hodnoty se nevypisovaly) našla:
  - **v historii**, i když je pozdější commity odstranily:
    - `CtuApp.Backend/service-account.json` (privátní klíč Firebase / Google service accountu),
    - Google API klíče v `secrets.xml`, `google-services.json`, `AndroidManifest.xml` a `BookApiService.cs`,
    - Sentry DSN v `Secrets.cs` a `MauiProgram.cs`,
    - hesla k databázi a tajné klíče (např. JWT, heslo do administrace) v `appsettings.json` a
      `docker-compose.yml`,
    - kompletní `bin/` a `obj/` složky z prvního commitu;
  - **na aktuálním `origin/master`:** `CtuApp.Backend/appsettings.json` stále obsahuje hodnoty hesla a
    klíče. Je potřeba ověřit, zda jde jen o vývojové zástupné hodnoty, nebo o produkční údaje;
  - v repozitáři **chybí licence** (`LICENSE`). Bez ní je kód veřejně viditelný, ale nikdo ho nesmí
    legálně použít;
  - v kódu a dokumentaci je osobní e-mailová adresa (gmail) a e-mail podpory na gmail.com (viz bod 9);
  - `TECHNICAL_DOCS.pdf` a README je potřeba před zveřejněním přečíst kvůli interním údajům
    (adresy serverů, postupy nasazení, jména).
- **Co by bylo potřeba před zveřejněním (k rozhodnutí):**
  1. **Rotovat všechna tajemství, která kdy byla v historii, bez ohledu na zveřejnění:** nový klíč
     service accountu a zneplatnění starého, nové / omezené Google API klíče (Maps, Firebase, Books),
     nové heslo DB, `Jwt:Key` a heslo administrace, Sentry DSN.
     Smazání souboru v novějším commitu nestačí. Rotace `Jwt:Key` odhlásí všechna zařízení (viz bod 2).
  2. **Vyčistit historii, nebo zveřejnit čistou kopii:**
     - buď přepsat historii (např. `git filter-repo`) a force-push, což vyžaduje domluvu se všemi,
       kdo mají klon;
     - nebo, jednodušeji a bezpečněji, založit **nový veřejný repozitář bez historie** (jen aktuální
       stav po vyčištění) a stávající nechat soukromý.
  3. **Vybrat licenci**, např. MIT / Apache-2.0 pro volné použití, nebo nechat „All rights reserved“
     a repozitář jen ukazovat. Ověřit práva k obsahu: logo a značka Čtu ve městě patří festivalu
     (zveřejnění odsouhlasit se spolkem), fonty jsou pod OFL (v pořádku), obálky knih v repozitáři nejsou.
  4. Doplnit README (popis, screenshoty, architektura, jak spustit s vlastními secrets přes
     `*.example` soubory) a nechat proběhnout GitHub secret scanning.
  5. Před zveřejněním zvážit i bezpečnost backendu: kód odhalí strukturu API (je chráněné JWT, ale
     doporučeno dořešit bod 2 a případně omezení počtu požadavků, aby se nezneužívalo např. hledání knih).
- **Má to smysl? (poznámka):**
  - **Pro CV / portfolio ano.** Je to reálná, nasazená aplikace (MAUI, ASP.NET Core, PostgreSQL,
    Docker, Firebase, mapy) s backendem. Pro tento účel stačí i varianta „čistá veřejná kopie“
    s dobrým README a screenshoty.
  - Pro festival je přínosem transparentnost a možnost, aby přispěli dobrovolníci. Vyžaduje ale
    údržbu (issues, PR) a souhlas spolku.
  - Alternativa bez zveřejnění: nechat repozitář soukromý a do CV dát case study se screenshoty
    (např. z `CTUapp_redesign_screenshots`), případně dát přístup konkrétním lidem.
- **Stav:** k prověření, čeká na rozhodnutí. Rotaci tajemství z historie doporučuji zvážit i v případě,
  že repozitář zůstane soukromý.

---

## Další doporučení (mimo uvedených 10 bodů, nižší priorita)

Tyto body vyšly z redesignu a nezávislého UX review; nejsou to funkční změny, ale je dobré o nich vědět.
Všechny čekají na schválení.

- **Česká data v celé aplikaci:** na záložce Akce se data nově formátují vždy česky; jinde (např. budoucí
  texty) se řídí jazykem telefonu. Zvážit nastavení kultury `cs-CZ` pro celou aplikaci.
- **Jednotné oslovení a terminologie:** obrazovka souhlasu vyká, zbytek aplikace tyká; v textech se
  objevují slova „streak“, „Device ID“, „Status knihy byl aktualizován“. Sjednotit podle tónu webu.
- **Vlastní výběr stavu knihy:** Picker otevírá nativní dialog Androidu (font Roboto, na anglickém
  telefonu „Cancel“). Lze nahradit vlastním spodním panelem v barvách značky.
- **Release build:** redesign byl testován v Debug buildech; před vydáním ověřit Release build
  (trimming/AOT) – nové komponenty se načítají i z kódu, trimming je potřeba zkontrolovat.
- **Popisy knih (HTML):** popisy se vykreslují jako HTML; Android u nich ignoruje výšku řádku a zkracování,
  takže působí hustěji a mohou být useknuté uprostřed slova.
- **Zbývající testovací data na produkci:** při testování zůstalo na serveru jedno testovací zařízení
  s daty a jedna registrace bez dat (viz závěrečná zpráva redesignu); řeší se samostatně.
