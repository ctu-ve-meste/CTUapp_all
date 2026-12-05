import { router, type Href } from 'expo-router';

const LOCK_MS = 700;
let lockedUntil = 0;

/**
 * Otevře obrazovku jen jednou – rychlé dvojí klepnutí (karta knihy, akce, Nastavení)
 * neotevře detail dvakrát. Druhé volání během ~0,7 s se ignoruje.
 */
export function pushOnce(href: Href, now: () => number = Date.now): boolean {
  const t = now();
  if (t < lockedUntil) return false;
  lockedUntil = t + LOCK_MS;
  router.push(href);
  return true;
}

/** Jen pro testy. */
export function resetNavigationLock() {
  lockedUntil = 0;
}
