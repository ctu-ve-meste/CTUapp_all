import { create } from 'zustand';
import { persist } from 'zustand/middleware';
import type { ReadingDayDto, StreakDto } from '@/api/types';
import { serverDayToKey, todayKey, type DayKey } from '@/lib/dates';
import { persistStorage } from '@/state/storage';
import { frozenDaysAfterRead } from './logic';

/**
 * Lokální deník. Kalendář se kreslí okamžitě z těchto dat (BUGS B1); server je zdroj pravdy
 * pro streak a kapky, historie dnů (readDays/freezedDays) je i na serveru (/userstreak/history) a po synchronizaci se slévá.
 */
type DenikState = {
  streak: number;
  freezes: number;
  /** Poslední den čtení podle serveru (server počítá den v Europe/Prague; dřív v UTC). */
  serverLastRead: DayKey | null;
  /** Poslední den čtení v lokálním čase zařízení – rozhoduje o stavu tlačítka „Čtu“. */
  localLastRead: DayKey | null;
  readDays: DayKey[];
  freezedDays: DayKey[];
  lastSyncAt: number;

  applyServer: (dto: StreakDto) => void;
  applyRead: (dto: StreakDto, today?: DayKey) => void;
  /** Doplní kalendář z historie na serveru (po přeinstalaci / na novém telefonu). */
  mergeHistory: (days: ReadingDayDto[]) => void;
  reset: () => void;
};

const initial = {
  streak: 0,
  freezes: 0,
  serverLastRead: null,
  localLastRead: null,
  readDays: [] as DayKey[],
  freezedDays: [] as DayKey[],
  lastSyncAt: 0,
};

const addUnique = (list: DayKey[], items: DayKey[]) => Array.from(new Set([...list, ...items])).sort();

export const useDenikStore = create<DenikState>()(
  persist(
    (set, get) => ({
      ...initial,
      applyServer: (dto) => {
        const serverLastRead = serverDayToKey(dto.lastReadDay);
        const today = todayKey();
        const s = get();
        // Server už eviduje dnešní čtení (např. po přeinstalaci) → zobraz jako přečteno.
        const readToday = serverLastRead === today && dto.currentStreak > 0;
        set({
          streak: dto.currentStreak,
          freezes: dto.currentFreezes,
          serverLastRead,
          localLastRead: readToday ? today : s.localLastRead,
          readDays: readToday ? addUnique(s.readDays, [today]) : s.readDays,
          lastSyncAt: Date.now(),
        });
      },
      applyRead: (dto, today = todayKey()) => {
        const s = get();
        const frozen = frozenDaysAfterRead({
          prevLastRead: s.localLastRead ?? s.serverLastRead,
          prevStreak: s.streak,
          newStreak: dto.currentStreak,
          today,
        });
        set({
          streak: dto.currentStreak,
          freezes: dto.currentFreezes,
          serverLastRead: serverDayToKey(dto.lastReadDay),
          localLastRead: today,
          readDays: addUnique(s.readDays, [today]),
          freezedDays: addUnique(s.freezedDays, frozen),
          lastSyncAt: Date.now(),
        });
      },
      mergeHistory: (days) => {
        const s = get();
        const read = days.filter((d) => !d.frozen).map((d) => d.day);
        const frozen = days.filter((d) => d.frozen).map((d) => d.day);
        const readDays = addUnique(s.readDays, read);
        const freezedDays = addUnique(s.freezedDays, frozen);
        if (readDays.length === s.readDays.length && freezedDays.length === s.freezedDays.length) return;
        set({ readDays, freezedDays });
      },
      reset: () => set({ ...initial }),
    }),
    {
      name: 'ctu-denik',
      storage: persistStorage,
      version: 1,
      partialize: ({ applyServer: _a, applyRead: _b, mergeHistory: _m, reset: _c, ...rest }) => rest,
    },
  ),
);

export function isReadToday(s: Pick<DenikState, 'localLastRead'>, today = todayKey()): boolean {
  return s.localLastRead === today;
}
