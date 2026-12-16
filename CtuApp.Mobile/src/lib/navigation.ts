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
  if (!safeNavigate(() => router.push(href))) return false;
  lockedUntil = t + LOCK_MS;
  return true;
}

/**
 * Zavolá imperativní router, ale nespadne, když ještě není připravený.
 * Na pomalých telefonech (a v testech Google Play) může klepnutí nebo obnovení
 * posledního tabu přijít dřív, než se router po startu připojí. Expo Router pak
 * hází „The imperative router is unavailable before the first render has finished.“
 * Takové klepnutí jen ignorujeme, uživatel ho zopakuje.
 */
export function safeNavigate(action: () => void): boolean {
  try {
    action();
    return true;
  } catch {
    return false;
  }
}

/** Jen pro testy. */
export function resetNavigationLock() {
  lockedUntil = 0;
}
