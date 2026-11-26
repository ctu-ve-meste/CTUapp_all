import { plural } from '@/i18n/cs';
import { addDays, diffDays, serverDayToKey, toDayKey, parseApiDate } from '@/lib/dates';
import { decodeJwt, isTokenExpiring } from '@/auth/jwt';

describe('plural', () => {
  it('česká pravidla', () => {
    expect([0, 1, 2, 4, 5, 11, 22].map((n) => plural(n, 'den', 'dny', 'dní'))).toEqual([
      'dní',
      'den',
      'dny',
      'dny',
      'dní',
      'dní',
      'dní',
    ]);
  });
});

describe('dates', () => {
  it('den z data serveru bez posunu časového pásma', () => {
    expect(serverDayToKey('2026-11-26T00:00:00Z')).toBe('2026-11-26');
    expect(serverDayToKey(null)).toBeNull();
  });
  it('aritmetika dní přes přechod na letní čas', () => {
    expect(addDays('2026-03-28', 2)).toBe('2026-03-30');
    expect(diffDays('2026-03-28', '2026-03-30')).toBe(2);
    expect(diffDays('2026-12-31', '2027-01-01')).toBe(1);
  });
  it('lokální klíč dne', () => {
    expect(toDayKey(new Date(2026, 0, 5, 23, 59))).toBe('2026-01-05');
  });
  it('datum akce bez zóny = UTC', () => {
    expect(parseApiDate('2026-09-12T16:00:00').toISOString()).toBe('2026-09-12T16:00:00.000Z');
    expect(parseApiDate('2026-09-12T16:00:00+02:00').toISOString()).toBe('2026-09-12T14:00:00.000Z');
  });
});

describe('jwt', () => {
  const make = (payload: object) =>
    `x.${Buffer.from(JSON.stringify(payload)).toString('base64').replace(/=+$/, '').replace(/\+/g, '-').replace(/\//g, '_')}.y`;
  it('dekóduje DeviceId a exp', () => {
    expect(decodeJwt(make({ DeviceId: 'abc', exp: 10 }))).toEqual({ DeviceId: 'abc', exp: 10 });
  });
  it('obnova 1 den před vypršením', () => {
    const now = 1_000_000_000_000;
    expect(isTokenExpiring(make({ exp: now / 1000 + 3 * 86400 }), now)).toBe(false);
    expect(isTokenExpiring(make({ exp: now / 1000 + 3600 }), now)).toBe(true);
    expect(isTokenExpiring(null, now)).toBe(true);
    expect(isTokenExpiring('garbage', now)).toBe(true);
  });
});
