# Přechod mobilní aplikace z .NET MAUI na Expo – rozhodnutí a zadání

Potvrzeno vlastníkem 2026-11-26. Dokument slouží jako zadání pro další session Claude Code.

## Rozhodnutí

| Vrstva | Rozhodnutí | Důvod |
|---|---|---|
| Mobilní aplikace | **Přepsat z .NET MAUI do Expo (React Native + TypeScript)** | MAUI brzdí vývoj přes AI: pády bez stack trace, nesoulad verzí MAUI balíčků, ruční řešení tranzitivních balíčků, AI nemůže appku spustit (emulátor bez KVM). Appka je malá (7 stránek), uživatelé reálně nejsou, takže přepis je bez rizika. |
| Backend | **Nechat ASP.NET Core (C#), upgradovat z .NET 8 na .NET 10** | Kód je čistý a zdokumentovaný, AI v C# píše dobře. .NET 8 končí podporu 10. 11. 2026. |
| Databáze | **Nechat PostgreSQL** | `pg_trgm` + GIN indexy, upsert podle EAN, relační model. Jiná DB by nic nepřinesla. |
| Úložiště souborů | **Přidat object storage (Cloudflare R2)** | Fotky ze soutěže a zálohy DB nepatří do Postgresu ani do `wwwroot` na disku. |
| Mapy | **Mapy.com (dlaždice přes API) + MapLibre** místo Google Maps | Odpadá Google billing a SHA-1 otisky podpisových klíčů. |
| PR #3 (`fix/bugs-2026-11-23`) | **Nemergovat** | Do MAUI se už neinvestuje. |

## Kontext

- **Uživatelé:** čtenáři z ~10 knihoven po ČR (rozšíření v roce 2027), jen Android. Aktuálně v Play Store prakticky 1 aktivní uživatel, takže **migrace dat stávajících uživatelů není potřeba** (stačí „přeinstalujte si appku“).
- **Termín:** festival je v září 2027. Nová appka v Play Store co nejdřív, nejpozději do léta 2027.
- **Vývoj:** vše dělá AI (vibecoding), vlastník řídí. Žádný Mac. Rozpočet blízký nule.
- **Design:** redesign 2027 na větvi `redesign/ctuapp-2027` je **specifikace**, ne kód k přenesení: barvy, typografie, komponenty (`Resources/Styles/Tokens.xaml`, `Colors.xaml`, `Typography.xaml`, `Controls.xaml`, `Icons.xaml`, `Templates.xaml`, ikony v `Resources/Images/*.svg`). Brand Čtu ve městě: černobílá + žlutá.
- **Známé problémy k vyřešení v nové appce:** `docs/BUGS_2026-11-23.md` a `docs/REDESIGN_FOLLOW_UP.md` na větvi `redesign/ctuapp-2027` (rychlý Deník z lokálních dat, cache záložek, obnovení poslední záložky, neprůhledný bottom sheet, prázdné stavy, akce bez povolené polohy, den přečtení v lokálním čase, ne v UTC atd.).

## Rozsah

### Fáze 1 – přepis stávajících funkcí (priorita, co nejdřív)
- Expo projekt v nové složce `CtuApp.Mobile/` (MAUI složka zůstává, dokud nová appka nevyjde).
- Obrazovky podle Shellu v MAUI: Deník (kalendář + streak), Mapa/Akce (mapa + seznam + filtry + detail akce), Seznamka (swipe karty knih), Moje knihy / Polička, Detail knihy, Nastavení, souhlas s podmínkami (`ConstentPage`) a tutoriály.
- Stejné API backendu – kontrakt je v `TECHNICAL_DOCS.md`, kapitola 3. Auth: anonymní `deviceId` + `deviceSecret` → JWT (`POST /api/auth/register`), uložit v `expo-secure-store`.
- Push: `expo-notifications` s **nativním FCM tokenem** (`getDevicePushTokenAsync`), aby backend (FirebaseAdmin) zůstal beze změny.
- Sentry: `@sentry/react-native`.
- Texty UI česky, centralizované v jednom souboru (ne natvrdo v komponentách).
- Mapa: MapLibre (`@maplibre/maplibre-react-native`) s dlaždicemi Mapy.com (API klíč z developer.mapy.com, atribuce a logo Mapy.com podle jejich podmínek). Vyžaduje Expo dev build (ne Expo Go).
- Build přes EAS / GitHub Actions. **Stejné `applicationId` `cz.ctuvemeste.app`**, stejný upload klíč, `versionCode` > 14, aby šlo o update stávající appky v Play Store.

### Fáze 1 – backend (souběžně)
- Upgrade na .NET 10 (EF Core, Npgsql a ostatní balíčky na odpovídající verze), ověřit migrace a build.
- `docker-compose`: healthcheck Postgresu + `depends_on: condition: service_healthy`, noční `pg_dump` do R2.

### Fáze 2 – akce pro 10 knihoven
- U `Akce` (a `Filter`) přidat vazbu na knihovnu/město (sloupec nebo entita `Knihovna`), filtr v appce.
- Import akcí z **Google Forms → Google Sheets**: backendový import (tlačítko v adminu nebo noční worker), upsert podle ID řádku, robustní parsování českých dat a diakritiky. **Žádné ruční SQL skripty.** Vzor: existující importní workery (Euromedia/Kosmas/NKP).
- Žádné účty pro knihovny – akce zadává/importuje vlastník.

### Fáze 3 – fotosoutěž (před festivalem 2027)
- Focení / výběr fotky v appce (`expo-image-picker` / `expo-camera`), upload do R2 (pre-signed URL z backendu).
- Moderace před zveřejněním, souhlas při nahrání, pravidla soutěže, mazání na žádost. **GDPR: na fotkách mohou být děti.** Aktualizovat `privacy.html` a `tos.html`.
- Kontakt na soutěžícího (e-mail) jen pro soutěž, s výslovným souhlasem – čtenáři jinak zůstávají anonymní.

## Mimo rozsah
- iOS (možná za ~2 roky; Expo to pak umožní bez přepisu, build přes EAS bez Macu).
- Účty a přihlášení pro čtenáře (kromě kontaktu u soutěže).
- Administrace s účty a rolemi pro knihovny.
- Přepis backendu do jiného jazyka, změna databáze.
- Další vývoj v MAUI, merge PR #3.
- Migrace dat stávajících uživatelů.

## Prompt pro novou session Claude Code

```
Přečti docs/intent/prechod-na-expo.md – je to potvrzené rozhodnutí vlastníka, neotevírej
ho znovu. Pracuj na Fázi 1: přepis mobilní appky z .NET MAUI do Expo (React Native +
TypeScript) v nové složce CtuApp.Mobile/ a souběžně upgrade backendu na .NET 10.

Postup:
1. Nejdřív si projdi stávající MAUI appku (CTU_App/MauiApp1/MauiApp1/), TECHNICAL_DOCS.md
   (hlavně kap. 1.3 a 3 – API kontrakt) a větev redesign/ctuapp-2027: design tokeny
   v Resources/Styles/*.xaml a docs/BUGS_2026-11-23.md + docs/REDESIGN_FOLLOW_UP.md.
   Redesign ber jako specifikaci vzhledu, známé bugy oprav rovnou v nové appce.
2. Než začneš psát kód, napiš mi krátký plán (struktura projektu, knihovny, pořadí
   obrazovek) a počkej na schválení.
3. Pak stavěj po obrazovkách, každou jako samostatný commit. Po každé obrazovce ověř
   typecheck a lint a appku spusť (web nebo Android dev build), ať vidíš, že funguje.
   Co neověříš na zařízení, napiš výslovně jako neověřené.

Pevná pravidla:
- Backend API se kvůli appce nemění (kromě upgradu na .NET 10). Push přes nativní FCM
  token, aby FirebaseAdmin na backendu zůstal beze změny.
- Mapy: MapLibre + dlaždice Mapy.com, ne Google Maps.
- applicationId cz.ctuvemeste.app, versionCode > 14.
- UI česky, texty v jednom souboru. Žádné secrets v repu (jen .example šablony).
- PR #3 nemerguj a do MAUI kódu nesahej.
- Commituj na svou pracovní větev, PR otevři, až o to požádám.
```
