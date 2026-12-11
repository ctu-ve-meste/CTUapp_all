import { config } from '@/config';
import { api } from './client';
import type { AkceDto, BannerDto, BookDto, FilterDto, ReadingDayDto, ReadingStatus, StreakDto, TransferClaimResult, TransferCodeDto } from './types';

/** Všechna volání backendu (kontrakt: TECHNICAL_DOCS.md kap. 3). */
export const endpoints = {
  // Knihy
  searchBooks: (query: string) => api<BookDto[]>(`/books/search?query=${encodeURIComponent(query)}`),
  getBook: (id: number) => api<BookDto>(`/books/${id}`),
  dating: () => api<BookDto[]>('/books/dating'),
  reportBook: (title: string) => api<void>('/books/report', { method: 'POST', body: { title } }),

  // Polička
  shelf: () => api<BookDto[]>('/userbooks/list'),
  addToShelf: (bookId: number) => api<void>(`/userbooks/add?bookId=${bookId}`, { method: 'POST' }),
  removeFromShelf: (bookId: number) => api<void>(`/userbooks/${bookId}`, { method: 'DELETE' }),
  setStatus: (bookId: number, statusIndex: ReadingStatus) =>
    api<{ message: string }>(`/userbooks/${bookId}/status`, { method: 'PUT', body: { statusIndex } }),

  // Deník
  streak: (timeoutMs?: number) => api<StreakDto>('/userstreak', { timeoutMs }),
  streakHistory: (timeoutMs?: number) => api<ReadingDayDto[]>('/userstreak/history', { timeoutMs }),
  importStreakHistory: (readDays: string[], frozenDays: string[]) =>
    api<{ added: number }>('/userstreak/history/import', { method: 'POST', body: { readDays, frozenDays } }),
  markRead: () => api<StreakDto>('/userstreak/read', { method: 'POST' }),

  // Akce (anonymní)
  akce: () => api<AkceDto[]>('/akce', { auth: false }),
  filters: () => api<FilterDto[]>('/filter', { auth: false }),

  // Banner (anonymní; 204 = nic se neukazuje → undefined)
  banner: () => api<BannerDto | undefined>('/banner', { auth: false }),

  // Push – backend čeká holý JSON string s FCM tokenem
  registerPushToken: (fcmToken: string) => api<void>('/device/register', { method: 'POST', body: fcmToken }),

  // Přenos identity na jiný telefon (kód 15 minut, jednorázový)
  createTransferCode: () => api<TransferCodeDto>('/transfer/create', { method: 'POST' }),
  claimTransferCode: (code: string) => api<TransferClaimResult>('/transfer/claim', { method: 'POST', body: { code }, auth: false }),

  // GDPR
  deleteData: () => api<{ message: string }>('/security/delete-data', { method: 'DELETE' }),
};

/** URL obálky podle EAN (anonymní endpoint backendu, sám zkouší více zdrojů). */
export function coverUrl(book: Pick<BookDto, 'ean'>): string | null {
  return book.ean ? `${config.apiUrl}/books/cover/${encodeURIComponent(book.ean)}` : null;
}

/** URL obrázku akce: absolutní URL jak je, jinak soubor z /api/akce/image/. */
export function akceImageUrl(a: Pick<AkceDto, 'obrazek'>): string | null {
  const o = a.obrazek?.trim();
  if (!o) return null;
  if (/^https?:\/\//i.test(o)) return o;
  return `${config.apiUrl}/akce/image/${encodeURIComponent(o)}`;
}

export function authorsText(book: Pick<BookDto, 'authors'>, fallback: string): string {
  const names = (book.authors ?? []).map((a) => a.name).filter(Boolean);
  return names.length ? names.join(', ') : fallback;
}
