/** DTO podle TECHNICAL_DOCS.md kap. 3 a kontrolerů backendu (JSON camelCase). */

export type AuthorDto = { id: number; name: string };

export enum ReadingStatus {
  ChciCist = 0,
  PraveCtu = 1,
  Precteno = 2,
}

export type BookDto = {
  id: number;
  ean: string | null;
  title: string;
  description: string | null;
  imageUrl: string | null;
  publisher: string | null;
  series?: string | null;
  authors: AuthorDto[];
  statusIndex: number;
};

export type StreakDto = {
  currentStreak: number;
  currentFreezes: number;
  lastReadDay: string;
};

export type AkceDto = {
  id: number;
  nazev: string;
  popis: string | null;
  obrazek: string | null;
  obrazekUrl?: string | null;
  webUrl: string | null;
  lat: number;
  lng: number;
  datum: string;
  rocnik: string | null;
  identifikator: string | null;
};

export type FilterDto = { filterName: string; filterValue: string };

export type RegisterResponse = { token: string; deviceSecret: string | null };
