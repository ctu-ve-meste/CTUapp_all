/**
 * Design tokeny podle redesignu 2027 (větev redesign/ctuapp-2027, Resources/Styles/*.xaml),
 * které zrcadlí tokens.css webu ctuvemeste.cz. Brand: černobílá + žlutá.
 *
 * Pravidlo: žlutý text nikdy na bílé. Ve světlém motivu je žlutá jen výplň s černým textem a černým okrajem.
 */

export const fixed = {
  black: '#000000',
  white: '#FFFFFF',
  /** Žlutá ročníku 2027 – barvu ročníku měň jen tady (a v rocnikColors). */
  accent: '#FFE95A',
  onAccent: '#000000',
  scrim: 'rgba(0,0,0,0.98)',
} as const;

/**
 * Barvy ročníků festivalu (piny, tečky ve filtrech). Klíč = hodnota `rocnik` z API.
 * Nový ročník = přidat řádek sem, nic dalšího (piny se kreslí z této barvy).
 */
export const rocnikColors: Record<string, string> = {
  '0': '#6B6B6B',
  '1': '#7FEAFF',
  '2': '#ABFF93',
  '3': '#DAC1FF',
  '4': fixed.accent,
};

export function rocnikColor(rocnik: string | null | undefined): string {
  return (rocnik && rocnikColors[rocnik.trim()]) || rocnikColors['0'];
}

export type Palette = {
  bg: string;
  card: string;
  cardRaised: string;
  line: string;
  ink: string;
  inkMuted: string;
  decor: string;
  accentInk: string;
  accentEdge: string;
  danger: string;
  /** Okraj tlačítka v akcentu: světlý 1.5, tmavý 0 */
  accentEdgeWidth: number;
  /** Pozadí bottom sheetu */
  sheet: string;
};

export const light: Palette = {
  bg: '#FFFFFF',
  card: '#F5F5F2',
  cardRaised: '#EBEBE6',
  line: '#D9D9D4',
  ink: '#000000',
  inkMuted: '#4D4D4D',
  decor: '#9A9A9A',
  accentInk: '#000000',
  accentEdge: '#000000',
  danger: '#C62828',
  accentEdgeWidth: 1.5,
  sheet: '#FFFFFF',
};

export const dark: Palette = {
  bg: '#000000',
  card: '#111111',
  cardRaised: '#1C1C1C',
  line: '#2E2E2E',
  ink: '#FFFFFF',
  inkMuted: '#C4C4C4',
  decor: '#6B6B6B',
  accentInk: '#FFE95A',
  accentEdge: '#FFE95A',
  danger: '#FF6B6B',
  accentEdgeWidth: 0,
  sheet: '#111111',
};

export const space = { s1: 4, s2: 8, s3: 16, s4: 24, s5: 40, s6: 64, gutter: 20 } as const;
export const radius = { sm: 4, card: 12, pill: 999 } as const;
export const touch = 48;

export const fonts = {
  head: 'BricolageBold',
  headRegular: 'Bricolage',
  body: 'Merriweather',
  bodyItalic: 'MerriweatherItalic',
  bodyBold: 'MerriweatherBold',
} as const;

/** Dekorativní knižní hřbety (logo Čtu ve městě). */
export const spinesSuffix = '/|||/||/';
export const spinesPattern = '/|||/||/||||/||/';

/** Letter spacing: em × velikost písma */
export const track = { head: -0.02, label: 0.18 } as const;

type TextStyleToken = {
  fontFamily: string;
  fontSize: number;
  lineHeight?: number;
  letterSpacing?: number;
  textTransform?: 'uppercase';
  muted?: boolean;
  accent?: boolean;
};

export const typography = {
  number: { fontFamily: fonts.head, fontSize: 96, lineHeight: 100, letterSpacing: -0.64 },
  display: { fontFamily: fonts.head, fontSize: 44, lineHeight: 48, letterSpacing: 44 * track.head },
  h1: { fontFamily: fonts.head, fontSize: 30, lineHeight: 36, letterSpacing: 30 * track.head },
  h2: { fontFamily: fonts.head, fontSize: 26, lineHeight: 32, letterSpacing: 26 * track.head },
  h3: { fontFamily: fonts.head, fontSize: 20, lineHeight: 26, letterSpacing: 20 * track.head },
  h4: { fontFamily: fonts.head, fontSize: 17, lineHeight: 22 },
  kicker: { fontFamily: fonts.head, fontSize: 13, lineHeight: 18, letterSpacing: 13 * track.label, textTransform: 'uppercase', muted: true },
  kickerAccent: { fontFamily: fonts.head, fontSize: 13, lineHeight: 18, letterSpacing: 13 * track.label, textTransform: 'uppercase', accent: true },
  lead: { fontFamily: fonts.body, fontSize: 18, lineHeight: 27 },
  body: { fontFamily: fonts.body, fontSize: 16, lineHeight: 25.6 },
  bodyMuted: { fontFamily: fonts.body, fontSize: 16, lineHeight: 25.6, muted: true },
  small: { fontFamily: fonts.body, fontSize: 14, lineHeight: 19.6 },
  smallMuted: { fontFamily: fonts.body, fontSize: 14, lineHeight: 19.6, muted: true },
  meta: { fontFamily: fonts.body, fontSize: 13, lineHeight: 18, muted: true },
  label: { fontFamily: fonts.head, fontSize: 14, lineHeight: 18 },
} satisfies Record<string, TextStyleToken>;

export type TypographyVariant = keyof typeof typography;
