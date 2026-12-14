import { useCallback, useEffect, useRef } from 'react';
import { create } from 'zustand';
import { AppState } from 'react-native';
import { endpoints } from '@/api/endpoints';
import { getIdentityGeneration } from '@/api/client';
import { config } from '@/config';
import { useDenikStore } from './store';

const MIN_SYNC_INTERVAL_MS = 60_000;

/** Historie dnů: stáhne ze serveru a to, co zná jen telefon, na server doplní. Chyby nevadí, zkusí se příště. */
async function syncHistory(gen: number): Promise<void> {
  try {
    const server = await endpoints.streakHistory(config.backgroundSyncTimeoutMs, gen);
    const store = useDenikStore.getState();
    store.mergeHistory(server);
    const known = new Set(server.map((d) => d.day));
    const { readDays, freezedDays } = useDenikStore.getState();
    const missingRead = readDays.filter((d) => !known.has(d));
    const missingFrozen = freezedDays.filter((d) => !known.has(d));
    if (missingRead.length || missingFrozen.length) await endpoints.importStreakHistory(missingRead, missingFrozen, gen);
  } catch {
    // historie je doplněk, streak se zobrazí i bez ní
  }
}

/** Stav poslední synchronizace (nepersistuje se). */
export const useDenikSyncStatus = create<{ failed: boolean }>(() => ({ failed: false }));

/**
 * Synchronizace streaku na pozadí: při startu a při návratu appky do popředí,
 * ne při každém přepnutí tabu (BUGS B1, B11). Krátký timeout, při chybě zůstávají lokální data.
 */
export function useDenikSync() {
  const applyServer = useDenikStore((s) => s.applyServer);
  const running = useRef(false);

  const sync = useCallback(
    async (force = false) => {
      if (running.current) return;
      if (!force && Date.now() - useDenikStore.getState().lastSyncAt < MIN_SYNC_INTERVAL_MS) return;
      running.current = true;
      // Celá synchronizace patří jedné identitě: když se během ní provede přenos, odpovědi se zahodí.
      const gen = getIdentityGeneration();
      try {
        const dto = await endpoints.streak(config.backgroundSyncTimeoutMs, gen);
        applyServer(dto);
        await syncHistory(gen);
        useDenikSyncStatus.setState({ failed: false });
      } catch {
        useDenikSyncStatus.setState({ failed: true });
      } finally {
        running.current = false;
      }
    },
    [applyServer],
  );

  useEffect(() => {
    sync(true);
    const sub = AppState.addEventListener('change', (st) => {
      if (st === 'active') sync();
    });
    return () => sub.remove();
  }, [sync]);

  return sync;
}
