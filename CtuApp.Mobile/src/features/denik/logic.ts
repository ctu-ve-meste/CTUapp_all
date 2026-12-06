import { addDays, diffDays, type DayKey } from '@/lib/dates';

/**
 * Dny, které zachránila kapka (jen pro zobrazení v kalendáři; streak i kapky počítá server).
 * Pokud server po „Čtu“ sérii prodloužil a mezi posledním čtením a dneškem byla mezera,
 * vynechané dny pokryly kapky – jinak by série spadla na 1.
 *
 * Záměrně se nekontroluje lokální počet kapek: o tom, jestli mezeru pokryly, rozhoduje server
 * (kapky spotřebuje až při „Čtu“ a jen tolik, kolik mezera vyžaduje). Když nestačí, vrátí sérii 1.
 */
export function frozenDaysAfterRead(params: {
  prevLastRead: DayKey | null;
  prevStreak: number;
  newStreak: number;
  today: DayKey;
}): DayKey[] {
  const { prevLastRead, prevStreak, newStreak, today } = params;
  if (!prevLastRead || newStreak <= prevStreak || prevStreak <= 0) return [];
  const missed = diffDays(prevLastRead, today) - 1;
  if (missed <= 0) return [];
  return Array.from({ length: missed }, (_, i) => addDays(prevLastRead, i + 1));
}

export type CalendarCell = {
  key: DayKey;
  day: number;
  inMonth: boolean;
};

/** Mřížka měsíce od pondělí, 5 nebo 6 týdnů. `month` 0–11. */
export function monthGrid(year: number, month: number): CalendarCell[] {
  const first = new Date(year, month, 1);
  const offset = (first.getDay() + 6) % 7; // pondělí = 0
  const daysInMonth = new Date(year, month + 1, 0).getDate();
  const weeks = Math.ceil((offset + daysInMonth) / 7);
  const cells: CalendarCell[] = [];
  for (let i = 0; i < weeks * 7; i++) {
    const d = new Date(year, month, 1 - offset + i);
    const key = `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
    cells.push({ key, day: d.getDate(), inMonth: d.getMonth() === month });
  }
  return cells;
}
