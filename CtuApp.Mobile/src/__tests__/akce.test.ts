import type { AkceDto } from '@/api/types';
import { buildFilterChips, calendarUrl, defaultFilters, eventStatus, filterAkce, quickFilterAkce, shareText, sortAkce } from '@/features/akce/logic';
import { htmlToText } from '@/lib/html';

import { clusterAkce } from '@/features/akce/cluster';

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

describe('clusterAkce', () => {
  const near = [a(1, '2026-01-01T00:00:00', '4'), a(2, '2026-01-01T00:00:00', '4')].map((x, i) => ({ ...x, lng: 14.42 + i * 0.001, lat: 50.08 }));
  const far = { ...a(3, '2026-01-01T00:00:00', '4'), lng: 16.6, lat: 49.2 };
  it('blízké akce shlukne při malém zoomu', () => {
    const pts = clusterAkce([...near, far], 6);
    expect(pts.filter((p) => p.type === 'cluster')).toHaveLength(1);
    expect(pts.filter((p) => p.type === 'pin')).toHaveLength(1);
  });
  it('při velkém zoomu vždy jednotlivé piny', () => {
    expect(clusterAkce([...near, far], 14).every((p) => p.type === 'pin')).toBe(true);
  });
  it('ignoruje akce bez souřadnic', () => {
    expect(clusterAkce([{ ...far, lat: 0, lng: 0 }], 6)).toHaveLength(0);
  });
});


describe('rychlé filtry, kalendář, sdílení', () => {
  const now = new Date('2026-09-12T10:00:00Z');
  const list = [a(1, '2026-09-12T12:00:00', '3'), a(2, '2026-09-13T12:00:00', '3'), a(3, '2026-09-01T12:00:00', '3')];
  it('dnes / nadcházející', () => {
    expect(quickFilterAkce(list, 'today', now).map((x) => x.id)).toEqual([1]);
    expect(quickFilterAkce(list, 'upcoming', now).map((x) => x.id)).toEqual([1, 2]);
  });
  it('odkaz do kalendáře a text ke sdílení', () => {
    const url = calendarUrl(list[0], 'Popis');
    expect(url).toContain('calendar.google.com');
    expect(url).toContain('dates=20260912T120000Z%2F20260912T133000Z');
    expect(shareText({ ...list[0], webUrl: 'https://ctuvemeste.cz/x' }, '12. 9.')).toBe('A1 – 12. 9.\nhttps://ctuvemeste.cz/x');
  });
});
