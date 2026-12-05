import AsyncStorage from '@react-native-async-storage/async-storage';
import { QueryClient } from '@tanstack/react-query';
import { createAsyncStoragePersister } from '@tanstack/query-async-storage-persister';
import { ApiError } from './client';

/**
 * Cache dat (BUGS B10/B11): přepínání tabů nic znovu nenačítá, data se drží 5 min jako čerstvá
 * a persistují se na disk – po zabití procesu se zobrazí hned a obnoví na pozadí.
 */
export const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 5 * 60_000,
      gcTime: 7 * 24 * 60 * 60_000,
      refetchOnWindowFocus: false,
      retry: (count, err) => {
        if (err instanceof ApiError && err.kind === 'http' && err.status < 500) return false;
        return count < 1;
      },
    },
  },
});

export const queryPersister = createAsyncStoragePersister({
  storage: AsyncStorage,
  key: 'ctu-query-cache',
  throttleTime: 1000,
});

export const PERSIST_MAX_AGE = 7 * 24 * 60 * 60_000;

/** Klíče dotazů na jednom místě. */
export const qk = {
  shelf: ['shelf'] as const,
  dating: ['dating'] as const,
  akce: ['akce'] as const,
  filters: ['filters'] as const,
  book: (id: number) => ['book', id] as const,
  search: (q: string) => ['search', q] as const,
};
