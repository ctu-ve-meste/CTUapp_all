import { create } from 'zustand';
import { persist } from 'zustand/middleware';
import { persistStorage } from './storage';

export type ThemePref = 'auto' | 'light' | 'dark';
export type TabName = 'index' | 'policka' | 'seznamka' | 'akce';
export type TutorialKey = 'denik' | 'policka' | 'seznamka' | 'akce';
/** Nabídka večerní připomínky (BUGS 17): pending = ještě nenabídnuto, later = „Teď ne“ (zkusit po 1. Čtu), done. */
export type ReminderPrompt = 'pending' | 'later' | 'done';
export type MapViewState = { lng: number; lat: number; zoom: number };

type AppState = {
  agreedToLegal: boolean;
  themePref: ThemePref;
  seenTutorials: Partial<Record<TutorialKey, boolean>>;
  /** Poslední otevřený tab – po zabití procesu se appka vrátí sem (BUGS B10). */
  lastTab: TabName;
  /** Poslední pohled mapy (REDESIGN_FOLLOW_UP F8). */
  mapView: MapViewState | null;
  akceMode: 'map' | 'list';
  /** Aktivní filtry akcí (identifikátory). null = výchozí (aktuální ročník). */
  akceFilters: string[] | null;
  lastRegisteredPushToken: string | null;
  reminderPrompt: ReminderPrompt;
  /** Id banneru, který uživatel zavřel (nový banner má nové id). */
  dismissedBannerId: string | null;
  /** Jen testovací verze: ukázková data v kartě „Co dnes“. */
  demoCoDnes: boolean;

  agree: () => void;
  setThemePref: (p: ThemePref) => void;
  markTutorialSeen: (k: TutorialKey) => void;
  /** Znovu ukáže návody všech záložek (Nastavení). */
  resetTutorials: () => void;
  setLastTab: (t: TabName) => void;
  setMapView: (v: MapViewState) => void;
  setAkceMode: (m: 'map' | 'list') => void;
  setAkceFilters: (f: string[]) => void;
  setLastRegisteredPushToken: (t: string | null) => void;
  setReminderPrompt: (p: ReminderPrompt) => void;
  dismissBanner: (id: string) => void;
  setDemoCoDnes: (v: boolean) => void;
  /** Smazání dat: zpět na výchozí stav (souhlas znovu). */
  reset: () => void;
};

const initial = {
  agreedToLegal: false,
  themePref: 'auto' as ThemePref,
  seenTutorials: {},
  lastTab: 'index' as TabName,
  mapView: null,
  akceMode: 'map' as const,
  akceFilters: null,
  lastRegisteredPushToken: null,
  reminderPrompt: 'pending' as ReminderPrompt,
  dismissedBannerId: null as string | null,
  demoCoDnes: false,
};

export const useAppStore = create<AppState>()(
  persist(
    (set) => ({
      ...initial,
      agree: () => set({ agreedToLegal: true }),
      setThemePref: (themePref) => set({ themePref }),
      markTutorialSeen: (k) => set((s) => ({ seenTutorials: { ...s.seenTutorials, [k]: true } })),
      resetTutorials: () => set({ seenTutorials: {} }),
      setLastTab: (lastTab) => set({ lastTab }),
      setMapView: (mapView) => set({ mapView }),
      setAkceMode: (akceMode) => set({ akceMode }),
      setAkceFilters: (akceFilters) => set({ akceFilters }),
      setLastRegisteredPushToken: (lastRegisteredPushToken) => set({ lastRegisteredPushToken }),
      setReminderPrompt: (reminderPrompt) => set({ reminderPrompt }),
      dismissBanner: (dismissedBannerId) => set({ dismissedBannerId }),
      setDemoCoDnes: (demoCoDnes) => set({ demoCoDnes }),
      reset: () => set({ ...initial }),
    }),
    { name: 'ctu-app', storage: persistStorage, version: 1 },
  ),
);
