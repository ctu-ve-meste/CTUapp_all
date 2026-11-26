/**
 * Datum „dne“ jako řetězec YYYY-MM-DD v lokálním čase zařízení (den čtení se počítá lokálně,
 * ne v UTC – viz REDESIGN_FOLLOW_UP F6).
 */
export type DayKey = string;

const pad = (n: number) => String(n).padStart(2, '0');

export function toDayKey(d: Date): DayKey {
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
}

export function todayKey(now: Date = new Date()): DayKey {
  return toDayKey(now);
}

export function parseDayKey(key: DayKey): Date {
  const [y, m, d] = key.split('-').map(Number);
  return new Date(y, m - 1, d);
}

export function addDays(key: DayKey, days: number): DayKey {
  const d = parseDayKey(key);
  d.setDate(d.getDate() + days);
  return toDayKey(d);
}

/** Počet dní mezi dvěma klíči (b − a). Odolné vůči přechodu na letní čas. */
export function diffDays(a: DayKey, b: DayKey): number {
  const [ay, am, ad] = a.split('-').map(Number);
  const [by, bm, bd] = b.split('-').map(Number);
  return Math.round((Date.UTC(by, bm - 1, bd) - Date.UTC(ay, am - 1, ad)) / 86_400_000);
}

/**
 * Server vrací `lastReadDay` jako půlnoc UTC daného dne (např. "2026-11-26T00:00:00Z").
 * Bereme z něj jen datum, žádný převod časových pásem (jinak by se den mohl posunout).
 */
export function serverDayToKey(iso: string | null | undefined): DayKey | null {
  if (!iso) return null;
  const m = /^(\d{4}-\d{2}-\d{2})/.exec(iso);
  return m ? m[1] : null;
}

/** Podíl uplynulého dne 0..1 (pro „doutnák“). */
export function dayProgress(now: Date = new Date()): number {
  const secs = now.getHours() * 3600 + now.getMinutes() * 60 + now.getSeconds();
  return Math.min(1, Math.max(0, secs / 86_400));
}

/** Datum akce od API: bez časové zóny = UTC (jako v MAUI), převedeno na Date. */
export function parseApiDate(iso: string): Date {
  const hasZone = /[zZ]|[+-]\d{2}:?\d{2}$/.test(iso);
  return new Date(hasZone ? iso : `${iso}Z`);
}

const dateFmt = new Intl.DateTimeFormat('cs-CZ', { weekday: 'long', day: 'numeric', month: 'long' });
const dateFmtYear = new Intl.DateTimeFormat('cs-CZ', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' });
const timeFmt = new Intl.DateTimeFormat('cs-CZ', { hour: 'numeric', minute: '2-digit' });

/** „pátek 12. září, 18:00“ (rok jen když není letošní). */
export function formatEventDate(d: Date, now: Date = new Date()): string {
  const day = (d.getFullYear() === now.getFullYear() ? dateFmt : dateFmtYear).format(d);
  return `${day}, ${timeFmt.format(d)}`;
}
