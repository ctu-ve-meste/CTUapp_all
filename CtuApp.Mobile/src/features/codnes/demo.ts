import type { AkceDto, BookDto } from '@/api/types';

/** Ukázková data pro náhled „Co dnes“ (jen když je zapnutý Demo v Nastavení testovací verze). */
export const demoBook: BookDto = {
  id: -1,
  ean: null,
  title: 'Dvanáct křesel',
  description: null,
  imageUrl: null,
  publisher: null,
  authors: [{ id: -1, name: 'Ilf a Petrov' }],
  statusIndex: 1,
};

export function demoEvent(now: Date = new Date()): AkceDto {
  const start = new Date(now);
  start.setHours(17, 0, 0, 0);
  if (start.getTime() < now.getTime()) start.setTime(now.getTime() + 2 * 3600_000);
  return {
    id: -1,
    nazev: 'Kafe&kniha (ukázka)',
    popis: null,
    obrazek: null,
    webUrl: null,
    lat: 49.6,
    lng: 17.2,
    datum: start.toISOString().replace('Z', ''),
    rocnik: null,
    identifikator: null,
  };
}
