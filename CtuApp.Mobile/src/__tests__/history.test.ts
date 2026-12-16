import { shelfNote, sortShelf } from '@/features/books/shelfSort';
import type { BookDto } from '@/api/types';
import { useDenikStore } from '@/features/denik/store';

const book = (id: number, title: string, extra: Partial<BookDto> = {}): BookDto => ({
  id, ean: null, title, description: null, imageUrl: null, publisher: null, authors: [], statusIndex: 0, ...extra,
});

describe('řazení poličky', () => {
  const books = [
    book(1, 'Žába', { addedAt: '2026-12-01T10:00:00Z', finishedAt: '2026-12-09T10:00:00Z' }),
    book(2, 'Auto', { addedAt: '2026-12-03T10:00:00Z' }),
    book(3, 'Čáp', { addedAt: '2026-12-02T10:00:00Z', finishedAt: '2026-12-10T10:00:00Z' }),
    book(4, 'Dům'),
  ];
  it('nejnovější přidané první, bez data na konci', () => {
    expect(sortShelf(books, 'added').map((b) => b.id)).toEqual([2, 3, 1, 4]);
  });
  it('podle dočtení: nejnovější první, nedočtené po přidání', () => {
    expect(sortShelf(books, 'finished').map((b) => b.id)).toEqual([3, 1, 2, 4]);
  });
  it('podle názvu česky', () => {
    expect(sortShelf(books, 'title').map((b) => b.title)).toEqual(['Auto', 'Čáp', 'Dům', 'Žába']);
  });
});

describe('historie dnů ze serveru', () => {
  it('slije dny čtení a kapek bez duplicit', () => {
    useDenikStore.getState().reset();
    useDenikStore.getState().mergeHistory([
      { day: '2026-12-07', readAt: '2026-12-07T12:00:00Z', frozen: false },
      { day: '2026-12-06', readAt: null, frozen: true },
    ]);
    useDenikStore.getState().mergeHistory([{ day: '2026-12-07', readAt: null, frozen: false }]);
    expect(useDenikStore.getState().readDays).toEqual(['2026-12-07']);
    expect(useDenikStore.getState().freezedDays).toEqual(['2026-12-06']);
  });
});


describe('řádek s datem v poličce', () => {
  const b = (statusIndex: number, extra: Partial<BookDto> = {}): BookDto => ({
    id: 1, ean: null, title: 'T', description: null, imageUrl: null, publisher: null, authors: [], statusIndex, ...extra,
  });
  it('přečtená kniha ukáže datum dočtení, jinak datum přidání', () => {
    expect(shelfNote(b(2, { finishedAt: '2026-12-12T10:00:00Z', addedAt: '2026-12-01T10:00:00Z' }))).toBe('Dočteno 12. 12. 2026');
    expect(shelfNote(b(2, { addedAt: '2026-12-01T10:00:00Z' }))).toBe('Přidáno 1. 12. 2026');
  });
  it('čtená a chci číst', () => {
    expect(shelfNote(b(1, { startedAt: '2026-12-05T10:00:00Z' }))).toBe('Začato 5. 12. 2026');
    expect(shelfNote(b(0, { addedAt: '2026-12-03T10:00:00Z' }))).toBe('Přidáno 3. 12. 2026');
  });
  it('bez data nic', () => {
    expect(shelfNote(b(0))).toBeNull();
  });
});
