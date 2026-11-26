import { useEffect, useState } from 'react';

type Persisted = {
  persist: { hasHydrated: () => boolean; onFinishHydration: (fn: () => void) => () => void };
};

/** True, až jsou všechny předané zustand stores načtené z disku. */
export function useHydrated(...stores: Persisted[]): boolean {
  const [done, setDone] = useState(() => stores.every((s) => s.persist.hasHydrated()));
  useEffect(() => {
    if (done) return;
    const check = () => {
      if (stores.every((s) => s.persist.hasHydrated())) setDone(true);
    };
    const unsubs = stores.map((s) => s.persist.onFinishHydration(check));
    check();
    return () => unsubs.forEach((u) => u());
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [done]);
  return done;
}
