import { create } from 'zustand';
import { persist } from 'zustand/middleware';
import { todayKey, type DayKey } from '@/lib/dates';
import { persistStorage } from '@/state/storage';

/**
 * Denní dávka Seznamky: co už uživatel dnes viděl (doleva i doprava) a pořadí dnešní várky.
 * Persistuje se, takže po restartu appky se karty neopakují. Nový den = nová dávka.
 */
type SeznamkaState = {
  day: DayKey | null;
  swipedIds: number[];
  batchIds: number[];
  ensureToday: () => void;
  setBatch: (ids: number[]) => void;
  markSwiped: (id: number) => void;
  reset: () => void;
};

export const BATCH_SIZE = 15;

export const useSeznamkaStore = create<SeznamkaState>()(
  persist(
    (set, get) => ({
      day: null,
      swipedIds: [],
      batchIds: [],
      ensureToday: () => {
        const today = todayKey();
        if (get().day !== today) set({ day: today, swipedIds: [], batchIds: [] });
      },
      setBatch: (batchIds) => set({ batchIds, day: todayKey() }),
      markSwiped: (id) => set((s) => ({ swipedIds: s.swipedIds.includes(id) ? s.swipedIds : [...s.swipedIds, id] })),
      reset: () => set({ day: null, swipedIds: [], batchIds: [] }),
    }),
    {
      name: 'ctu-seznamka',
      storage: persistStorage,
      version: 1,
      partialize: ({ day, swipedIds, batchIds }) => ({ day, swipedIds, batchIds }),
    },
  ),
);

/** Fisher–Yates, vrací novou kopii. */
export function shuffle<T>(arr: readonly T[], rnd: () => number = Math.random): T[] {
  const a = [...arr];
  for (let i = a.length - 1; i > 0; i--) {
    const j = Math.floor(rnd() * (i + 1));
    [a[i], a[j]] = [a[j], a[i]];
  }
  return a;
}

/** Nová várka: knihy, které dnes ještě nebyly, zamíchané, max BATCH_SIZE. */
export function pickBatch(allIds: number[], swiped: number[], rnd?: () => number): number[] {
  const seen = new Set(swiped);
  return shuffle(
    allIds.filter((id) => !seen.has(id)),
    rnd,
  ).slice(0, BATCH_SIZE);
}

/** Swipe se počítá od ~15 % šířky karty, nebo rychlým švihnutím (BUGS B5). */
export function swipeDecision(translationX: number, velocityX: number, cardWidth: number): -1 | 0 | 1 {
  'worklet';
  const threshold = Math.max(40, cardWidth * 0.15);
  const fling = 800;
  if (translationX > threshold || (velocityX > fling && translationX > 10)) return 1;
  if (translationX < -threshold || (velocityX < -fling && translationX < -10)) return -1;
  return 0;
}
