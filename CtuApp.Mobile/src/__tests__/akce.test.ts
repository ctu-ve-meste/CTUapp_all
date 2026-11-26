import type { AkceDto } from '@/api/types';
import { buildFilterChips, defaultFilters, eventStatus, filterAkce, sortAkce } from '@/features/akce/logic';
import { htmlToText } from '@/lib/html';

const a = (id: number, datum: string, rocnik: string, identifikator = rocnik): AkceDto => ({
  id,
  nazev: `A${id}`,
  popis: null,
  obrazek: null,
  webUrl: null,
  lat: 50,
  lng: 14,
  datum,
  rocnik,
  identifikator,
});

describe('eventStatus', () => {
  const now = new Date('2026-09-12T10:00:00Z');
  it('proběhlo / probíhá / za chvíli / zítra', () => {
    expect(eventStatus('2026-09-12T07:00:00', now).kind).toBe('past');
    expect(eventStatus('2026-09-12T09:30:00', now).kind).toBe('live');
    expect(eventStatus('2026-09-12T10:45:00', now)).toEqual({ kind: 'soon', minutes: 45 });
    expect(eventStatus('2026-09-13T10:00:00', now).kind).toBe('tomorrow');
    expect(eventStatus('2026-09-20T10:00:00', now).kind).toBe('upcoming');
  });
});

describe('filtry', () => {
  const akce = [a(1, '2026-09-12T10:00:00', '3'), a(2, '2027-09-12T10:00:00', '4'), a(3, '2027-09-12T10:00:00', '4', 'deti')];
  const chips = buildFilterChips(akce, [{ filterName: 'Pro děti', filterValue: 'deti' }, { filterName: 'Dup', filterValue: '4' }], (r) => `${r}. ročník`);
  it('ročníky z dat + DB filtry bez duplicit', () => {
    expect(chips.map((c) => c.id)).toEqual(['3', '4', 'deti']);
  });
  it('výchozí = nejnovější ročník', () => {
    expect(defaultFilters(chips)).toEqual(['4']);
    expect(filterAkce(akce, ['4']).map((x) => x.id)).toEqual([2]);
  });
  it('řazení: budoucí vzestupně, proběhlé na konec', () => {
    const now = new Date('2026-12-01T00:00:00Z');
    expect(sortAkce(akce, now).map((x) => x.id)).toEqual([2, 3, 1]);
  });
});

describe('htmlToText', () => {
  it('odrážky, odstavce, entity', () => {
    expect(htmlToText('<p>Ahoj&nbsp;<b>světe</b></p><ul><li>a</li><li>b &amp; c</li></ul>')).toBe('Ahoj světe\n\n• a\n• b & c');
  });
});
