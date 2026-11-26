import type { AkceDto, FilterDto } from '@/api/types';
import { parseApiDate } from '@/lib/dates';

export const EVENT_DURATION_MS = 90 * 60_000;

export type EventStatus =
  | { kind: 'past' }
  | { kind: 'live' }
  | { kind: 'soon'; minutes: number }
  | { kind: 'tomorrow' }
  | { kind: 'upcoming' };

/** Stav akce (jako v MAUI: akce trvá 1,5 h, čas bez zóny = UTC → lokální). */
export function eventStatus(datum: string, now: Date = new Date()): EventStatus {
  const start = parseApiDate(datum);
  const t0 = start.getTime();
  const n = now.getTime();
  if (n > t0 + EVENT_DURATION_MS) return { kind: 'past' };
  if (n >= t0) return { kind: 'live' };
  const sameDay = start.toDateString() === now.toDateString();
  if (sameDay) return { kind: 'soon', minutes: Math.max(1, Math.round((t0 - n) / 60_000)) };
  const tomorrow = new Date(now);
  tomorrow.setDate(tomorrow.getDate() + 1);
  if (start.toDateString() === tomorrow.toDateString()) return { kind: 'tomorrow' };
  return { kind: 'upcoming' };
}

export type FilterChip = { id: string; label: string; rocnik?: string };

/**
 * Čipy filtrů: ročníky odvozené z dat (nový ročník = nic se nemění v kódu) + filtry z DB.
 * Identifikátor ročníku = číslo ročníku; akce je vidět, když její `identifikator` je mezi zapnutými.
 */
export function buildFilterChips(akce: AkceDto[], dbFilters: FilterDto[], rocnikLabel: (r: string) => string): FilterChip[] {
  const years = Array.from(
    new Set(akce.map((a) => (a.rocnik ?? '').trim()).filter((r) => /^\d+$/.test(r) && r !== '0')),
  ).sort((a, b) => Number(a) - Number(b));
  const chips: FilterChip[] = years.map((r) => ({ id: r, label: rocnikLabel(r), rocnik: r }));
  const known = new Set(chips.map((c) => c.id.toLowerCase()));
  for (const f of dbFilters) {
    const id = f.filterValue?.trim();
    if (!id || !f.filterName?.trim() || known.has(id.toLowerCase())) continue;
    known.add(id.toLowerCase());
    chips.push({ id, label: f.filterName.trim() });
  }
  return chips;
}

/** Výchozí filtr = nejnovější ročník (MAUI mělo napevno 3. ročník). */
export function defaultFilters(chips: FilterChip[]): string[] {
  const years = chips.filter((c) => c.rocnik).map((c) => Number(c.rocnik));
  return years.length ? [String(Math.max(...years))] : [];
}

export function filterAkce(akce: AkceDto[], active: string[]): AkceDto[] {
  const set = new Set(active.map((a) => a.toLowerCase()));
  return akce.filter((a) => set.has((a.identifikator ?? '').trim().toLowerCase()));
}

/** Seznam: nadcházející a probíhající podle data vzestupně, proběhlé na konec (nejnovější první). */
export function sortAkce(akce: AkceDto[], now: Date = new Date()): AkceDto[] {
  const time = (a: AkceDto) => parseApiDate(a.datum).getTime();
  const isPast = (a: AkceDto) => time(a) + EVENT_DURATION_MS < now.getTime();
  return [...akce].sort((a, b) => {
    const pa = isPast(a);
    const pb = isPast(b);
    if (pa !== pb) return pa ? 1 : -1;
    return pa ? time(b) - time(a) : time(a) - time(b);
  });
}
