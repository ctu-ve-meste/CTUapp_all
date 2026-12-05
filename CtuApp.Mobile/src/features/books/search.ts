import type { BookDto } from '@/api/types';

/** Validace hledaného textu (stejná pravidla jako backend: 1–100 znaků, ne jen % a _). */
export function validateQuery(q: string): 'ok' | 'tooLong' | 'invalid' | 'empty' {
  const s = q.trim();
  if (!s) return 'empty';
  if (s.length > 100) return 'tooLong';
  if (/^[%_\s]+$/.test(s)) return 'invalid';
  return 'ok';
}

const norm = (s: string) =>
  s
    .toLocaleLowerCase('cs-CZ')
    .normalize('NFD')
    .replace(/[̀-ͯ]/g, '');

/** Lokální filtr poličky podle názvu a autora (bez diakritiky). */
export function matchesBook(book: BookDto, query: string): boolean {
  const q = norm(query.trim());
  if (!q) return true;
  return norm(book.title).includes(q) || book.authors.some((a) => norm(a.name).includes(q));
}

/**
 * Knihy, ke kterým appka obálku vůbec nenačte (chybí EAN), přesune na konec; jinak zachová pořadí ze serveru
 * (server už knihy bez známé obálky řadí na konec, tohle je pojistka pro starší backend).
 */
export function coverlessLast<T extends Pick<BookDto, 'ean'>>(books: T[]): T[] {
  const withCover = books.filter((b) => !!b.ean);
  return withCover.length === books.length ? books : [...withCover, ...books.filter((b) => !b.ean)];
}
