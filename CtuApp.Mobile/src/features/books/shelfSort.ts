import type { BookDto } from '@/api/types';

export type ShelfSort = 'added' | 'finished' | 'title';

const time = (iso: string | null | undefined): number => {
  const t = iso ? Date.parse(iso) : NaN;
  return Number.isFinite(t) ? t : -Infinity;
};

/** Seřadí knihy z poličky. Knihy bez data (starší záznamy) jdou na konec; shodné zůstávají v původním pořadí. */
export function sortShelf(books: BookDto[], mode: ShelfSort): BookDto[] {
  const indexed = books.map((b, i) => ({ b, i }));
  indexed.sort((x, y) => {
    let d = 0;
    if (mode === 'finished') d = time(y.b.finishedAt) - time(x.b.finishedAt) || time(y.b.addedAt) - time(x.b.addedAt);
    else if (mode === 'added') d = time(y.b.addedAt) - time(x.b.addedAt);
    else d = x.b.title.localeCompare(y.b.title, 'cs');
    return Number.isNaN(d) || d === 0 ? x.i - y.i : d;
  });
  return indexed.map((x) => x.b);
}
