/**
 * Všechny texty UI na jednom místě (čeština, tykání).
 * Komponenty texty nikdy nepíšou natvrdo – vždy `t.xxx` odsud.
 */

/** České plurály: 1 → one, 2–4 → few, 0 a 5+ → many. */
export function plural(n: number, one: string, few: string, many: string): string {
  const abs = Math.abs(n);
  if (abs === 1) return one;
  if (abs >= 2 && abs <= 4) return few;
  return many;
}

export const t = {
  common: {
    ok: 'OK',
    cancel: 'Zrušit',
    gotIt: 'Rozumím',
    error: 'Chyba',
    retry: 'Zkusit znovu',
    back: 'Zpět',
    settings: 'Nastavení',
    close: 'Zavřít',
    loading: 'Načítání',
    unknownAuthor: 'Neznámý autor',
    copied: 'Zkopírováno do schránky',
    slowServer: 'Server odpovídá pomalu, chvíli to potrvá…',
    coverUnavailable: 'Obálka není k dispozici',
  },

  errors: {
    network: 'Nepodařilo se spojit se serverem. Zkontroluj připojení a zkus to znovu.',
    timeout: 'Server neodpovídá. Zkus to prosím za chvíli.',
    server: 'Na serveru se něco pokazilo. Zkus to prosím za chvíli (možná právě probíhá údržba).',
    offlineCached: 'Jsi offline – zobrazuji naposledy načtená data.',
    serverDownTitle: 'Server je nedostupný',
  },

  tabs: {
    denik: 'Deník',
    policka: 'Polička',
    seznamka: 'Seznamka',
    akce: 'Akce',
  },

  consent: {
    kicker: 'Vítej v aplikaci',
    title: 'Než začneš, potřebujeme tvůj souhlas',
    lead:
      'Tvoje data jsou vždy anonymní a nikdy je nesdílíme s třetími stranami. Slouží jen k provozu tvé osobní poličky a čtenářské série – nepotřebuješ účet ani e-mail.',
    logoLabel: 'Čtu ve městě, opravdu čtenářský festival',
    privacy: 'Zásady ochrany osobních údajů',
    tos: 'Podmínky použití',
    note: 'Klepnutím na tlačítko potvrzuješ, že sis oba dokumenty přečetl(a) a souhlasíš s nimi.',
    agree: 'Souhlasím a pokračovat',
  },

  banner: {
    close: 'Zavřít oznámení',
    open: 'Otevřít odkaz',
  },

  denik: {
    kicker: 'Deník',
    title: 'Tvoje čtení',
    streakDays: (n: number) => `${plural(n, 'den', 'dny', 'dní')} v řadě`,
    drops: (n: number) => plural(n, 'kapka', 'kapky', 'kapek'),
    fuseCaption: 'Oheň dohoří o půlnoci. Přečti si dnes aspoň kousek.',
    fuseSafe: 'Dnes máš přečteno. Oheň je v bezpečí.',
    read: 'Čtu',
    sending: 'Odesílám…',
    done: 'Přečteno!',
    readError: 'Nepodařilo se uložit čtení. Zkontroluj připojení a zkus to znovu.',
    syncFailed: 'Nepodařilo se načíst stav ze serveru, zobrazuji uložená data.',
    calendar: 'Kalendář',
    prevMonth: 'Předchozí měsíc',
    nextMonth: 'Další měsíc',
    months: ['Leden', 'Únor', 'Březen', 'Duben', 'Květen', 'Červen', 'Červenec', 'Srpen', 'Září', 'Říjen', 'Listopad', 'Prosinec'],
    weekdays: ['Po', 'Út', 'St', 'Čt', 'Pá', 'So', 'Ne'],
    legendRead: 'přečteno',
    legendFrozen: 'zachráněno kapkou',
    legendToday: 'dnes',
    tutorial: {
      kicker: 'Deník',
      title: 'Udržuj oheň naživu',
      text: 'Každý den si něco přečti a klepni na „Čtu“. Když den vynecháš, oheň uhasí záchranná kapka vody – pokud nějakou máš.',
      note: 'Další kapku získáš za každých 50 dní v řadě.',
    },
    reminderOffer: {
      title: 'Večerní připomínka',
      text: 'Chceš, abychom ti večer připomněli čtení, ať ti neuhasne oheň? Pak tě telefon požádá o povolení oznámení.',
      yes: 'Ano',
      no: 'Teď ne',
      enabled: 'Připomínka zapnutá',
    },
    reminders: {
      smokeTitle: 'Cítíš ten kouř?',
      smokeBody: 'Plameny se blíží! Přečti si aspoň kousek, ať tvé úsilí nelehne popelem.',
      criticalTitle: 'Kritický stav!',
      criticalBody: 'Nemáš žádné kapky vody. Pokud dnes nic nepřečteš, tvoje série nenávratně skončí.',
    },
  },

  policka: {
    kicker: 'Polička',
    title: 'Moje knihy',
    searchPlaceholder: 'Hledej v poličce nebo v databázi…',
    saved: 'Uložené knihy',
    filterAll: 'Vše',
    sortAdded: 'Nejnovější',
    sortFinished: 'Dočtené',
    sortTitle: 'Název',
    emptyTitle: 'Polička je prázdná',
    emptyText: 'Najdi knihu vyhledáváním nahoře nebo si nějakou vyber v Seznamce.',
    emptyFilteredTitle: 'Tady zatím nic není',
    emptyFilteredText: 'V tomhle stavu nemáš žádnou knihu.',
    fromDb: 'Z databáze',
    add: 'Přidat',
    added: 'Přidáno do poličky',
    searching: 'Hledám…',
    alreadyOnShelf: 'Hledané knihy už máš v poličce nahoře.',
    notFoundTitle: 'Tato kniha není v databázi',
    notFoundText: 'Dej nám vědět a pokusíme se ji doplnit.',
    report: 'Nahlásit chybějící knihu',
    reportedTitle: 'Nahlášeno',
    reported: (title: string) => `Díky, knihu „${title}“ prověříme a pokusíme se ji doplnit.`,
    queryTooLong: 'Hledaný text je moc dlouhý (max. 100 znaků).',
    queryInvalid: 'Zadej prosím název knihy nebo jméno autora.',
    remove: 'Odebrat z poličky',
    removeTitle: 'Odebrat knihu?',
    removeText: 'Opravdu chceš knihu odebrat z poličky?',
    removeConfirm: 'Odebrat',
    statusLabel: 'Stav knihy',
    tutorial: {
      kicker: 'Polička',
      title: 'Tvoje polička a databáze',
      text: 'Vyhledávej v knihách, které už máš uložené. Pokud hledáš novou knihu, stačí napsat její název. Klepnutím na knihu zobrazíš detail.',
    },
  },

  status: {
    0: 'Chci číst',
    1: 'Čtu',
    2: 'Přečteno',
  } as Record<number, string>,

  kniha: {
    shelfState: 'Stav v poličce',
    notOnShelf: 'Kniha zatím není v poličce. Vyber stav a uložíme ji.',
    about: 'O čem je tato kniha?',
    noDescription: 'Popis zatím nemáme.',
    publisher: 'Vydavatel',
    isbn: 'ISBN',
    saved: 'Uloženo',
    saveError: 'Něco se pokazilo při ukládání. Zkus to znovu.',
    notFound: 'Knihu se nepodařilo načíst.',
  },

  seznamka: {
    kicker: 'Seznamka',
    title: 'Dnešní rande',
    refresh: 'Načíst novou várku',
    like: 'Chci číst',
    nope: 'Zahodit',
    stampLike: 'CHCI ČÍST.',
    stampNope: 'ZAHODIT.',
    emptyTitle: 'Pro dnešek vyčerpáno',
    emptyText: 'Vrať se zítra pro novou dávku, nebo načti novou várku.',
    allSeen: 'Z téhle várky už jsi všechno viděl(a). Zkus to znovu později.',
    warming: 'Server právě připravuje knihy. Zkus to za pár minut.',
    addError: 'Knihu se nepodařilo uložit do poličky.',
    tutorial: {
      kicker: 'Seznamka',
      title: 'Přejetím doleva nebo doprava objevuj knihy',
      text: 'Knihy, které chceš číst, rovnou uložíme do tvé poličky. Klepnutím na kartu zobrazíš podrobnosti.',
      left: '← ZAHODIT',
      right: 'CHCI ČÍST →',
    },
  },

  akce: {
    title: 'Akce',
    map: 'Mapa',
    list: 'Seznam',
    rocnik: (r: string) => `${r}. ročník`,
    count: (n: number) => `${n} ${plural(n, 'akce', 'akce', 'akcí')}`,
    emptyTitle: 'Žádné akce',
    emptyText: 'Pro vybrané filtry tu nic není. Zkus zapnout jiný ročník.',
    loadErrorTitle: 'Akce se nepodařilo načíst',
    statusPast: 'PROBĚHLO',
    statusLive: 'PRÁVĚ PROBÍHÁ',
    statusTomorrow: 'ZÍTRA',
    statusInMinutes: (m: number) => `ZA ${m} MIN`,
    statusInHours: (h: number, m: number) => `ZA ${h} H ${m} MIN`,
    navigate: 'Navigovat k akci',
    moreInfo: 'Více informací',
    noLocationHint: 'Povol polohu, ať na mapě uvidíš, kde jsi.',
    openSettings: 'Nastavení',
    mapKeyMissing: 'Mapa není nakonfigurovaná (chybí klíč Mapy.com).',
    clusterLabel: (n: number) => `${n} ${plural(n, 'akce', 'akce', 'akcí')}`,
    tutorial: {
      kicker: 'Akce',
      title: 'Zjisti, co se děje',
      text: 'Filtruj akce podle ročníku nahoře. Klepnutím na špendlík nebo na akci v seznamu zobrazíš podrobnosti a odkaz na web.',
    },
  },

  nastaveni: {
    kicker: 'Nastavení',
    title: 'Aplikace',
    appearance: 'Vzhled',
    theme: 'Motiv',
    themeAuto: 'Auto',
    themeLight: 'Světlý',
    themeDark: 'Tmavý',
    info: 'Informace',
    privacy: 'Zásady ochrany osobních údajů',
    tos: 'Podmínky použití',
    support: 'Kontaktovat podporu',
    supportSubject: 'Podpora aplikace: Čtu ve městě',
    supportBody: (p: { deviceId: string; version: string; os: string; login: string; lastSync: string }) =>
      `\n\n\n---\nDevice ID: ${p.deviceId}\nVerze aplikace: ${p.version}\nSystém: ${p.os}\nPřihlášení: ${p.login}\nPoslední synchronizace série: ${p.lastSync}`,
    loginValidUntil: (d: string) => `platné do ${d}`,
    loginExpired: 'vypršelo',
    loginNone: 'nepřihlášeno',
    never: 'zatím nikdy',
    noMailApp: 'Nenašli jsme poštovní aplikaci. Adresu podpory jsme zkopírovali do schránky.',
    diagnostics: 'Diagnostika',
    deviceId: 'Device ID',
    deviceIdUnknown: 'Zatím nepřiděleno',
    show: 'Zobrazit',
    hide: 'Skrýt',
    copy: 'Kopírovat',
    myData: 'Moje data',
    myDataText:
      'Smazáním odstraníš ze serveru svou poličku, sérii čtení a registraci pro oznámení. Aplikace pak začne od začátku.',
    deleteData: 'Smazat moje data',
    deleteTitle: 'Smazat data?',
    deleteText:
      'Opravdu chceš trvale smazat svou poličku, sérii čtení a historii z našeho serveru i z telefonu? Tento krok nelze vzít zpět.',
    deleteConfirm: 'Smazat',
    deleted: 'Data jsme smazali.',
    deleteError: 'Data se nepodařilo smazat. Zkontroluj připojení a zkus to znovu.',
    sources: 'Zdroje dat a obálek',
    sourcesList: [
      ['Kosmas a Euromedia', 'primární data a obálky'],
      ['Národní knihovna ČR', 'bibliografická data'],
      ['ObalkyKnih.cz', 'náhledy obálek'],
      ['Google Books a Open Library', 'doplňkové obálky'],
      ['Mapy.com', 'mapové podklady'],
    ] as [string, string][],
    motto: 'sedni si, čti, buď vidět.',
    version: (v: string) => `Verze ${v}`,
  },

  push: {
    channelName: 'Obecná oznámení',
    channelDescription: 'Oznámení o festivalech a akcích',
    reminderChannelName: 'Připomínky čtení',
    reminderChannelDescription: 'Večerní připomínka, ať ti neuhasne série čtení',
  },
} as const;

export type Strings = typeof t;
