import { useQuery, useMutation, useQueryClient, type QueryClient } from '@tanstack/react-query';
import { endpoints } from '@/api/endpoints';
import { qk } from '@/api/queryClient';
import { ReadingStatus, type BookDto } from '@/api/types';

export function useShelf() {
  return useQuery({ queryKey: qk.shelf, queryFn: endpoints.shelf });
}

/** Hledání v databázi (min. 3 znaky; debounce dělá volající). */
export function useBookSearch(query: string) {
  return useQuery({
    queryKey: qk.search(query),
    queryFn: () => endpoints.searchBooks(query),
    enabled: query.length > 2,
    staleTime: 10 * 60_000,
    gcTime: 30 * 60_000,
    retry: false,
    meta: { persist: false },
  });
}

/** Kniha pro detail: nejdřív z cache (polička, hledání, seznamka), jinak GET /books/{id}. */
export function useBook(id: number) {
  const qc = useQueryClient();
  return useQuery({
    queryKey: qk.book(id),
    queryFn: () => endpoints.getBook(id),
    initialData: () => findCachedBook(qc, id),
    enabled: Number.isFinite(id) && id > 0,
  });
}

export function findCachedBook(qc: QueryClient, id: number): BookDto | undefined {
  const fromShelf = qc.getQueryData<BookDto[]>(qk.shelf)?.find((b) => b.id === id);
  if (fromShelf) return fromShelf;
  for (const [, list] of qc.getQueriesData<BookDto[]>({ queryKey: ['search'] })) {
    const hit = list?.find((b) => b.id === id);
    if (hit) return hit;
  }
  return qc.getQueryData<BookDto[]>(qk.dating)?.find((b) => b.id === id);
}

/** Uloží knihu do cache detailu, aby se detail otevřel okamžitě. */
export function primeBook(qc: QueryClient, book: BookDto) {
  qc.setQueryData(qk.book(book.id), book);
}

type ShelfMutation =
  | { kind: 'add'; book: BookDto; status?: ReadingStatus }
  | { kind: 'status'; book: BookDto; status: ReadingStatus }
  | { kind: 'remove'; book: BookDto };

/**
 * Změny poličky s optimistickou aktualizací cache a invalidací po dokončení (BUGS B11).
 * Přidání se stavem = POST add + PUT status (stejně jako MAUI, API kontrakt beze změny).
 */
export function useShelfMutation() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (m: ShelfMutation) => {
      if (m.kind === 'remove') return endpoints.removeFromShelf(m.book.id);
      if (m.kind === 'add') {
        await endpoints.addToShelf(m.book.id);
        if (m.status !== undefined && m.status !== ReadingStatus.ChciCist) await endpoints.setStatus(m.book.id, m.status);
        return;
      }
      await endpoints.setStatus(m.book.id, m.status);
    },
    onMutate: async (m) => {
      await qc.cancelQueries({ queryKey: qk.shelf });
      const prev = qc.getQueryData<BookDto[]>(qk.shelf);
      const list = prev ?? [];
      let next: BookDto[];
      if (m.kind === 'remove') next = list.filter((b) => b.id !== m.book.id);
      else if (m.kind === 'add')
        next = list.some((b) => b.id === m.book.id)
          ? list
          : [{ ...m.book, statusIndex: m.status ?? ReadingStatus.ChciCist }, ...list];
      else next = list.map((b) => (b.id === m.book.id ? { ...b, statusIndex: m.status } : b));
      qc.setQueryData(qk.shelf, next);
      return { prev };
    },
    onError: (_e, _m, ctx) => {
      if (ctx?.prev) qc.setQueryData(qk.shelf, ctx.prev);
    },
    onSettled: () => {
      qc.invalidateQueries({ queryKey: qk.shelf });
    },
  });
}

/** Stav knihy v poličce, nebo null když v poličce není. */
export function useShelfStatus(bookId: number): ReadingStatus | null {
  const { data } = useShelf();
  const b = data?.find((x) => x.id === bookId);
  return b ? (b.statusIndex as ReadingStatus) : null;
}
