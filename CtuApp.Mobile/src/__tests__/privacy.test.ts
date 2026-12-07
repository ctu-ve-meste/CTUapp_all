/* global jest */
import { stripQuery } from '@/lib/sentry';
import { config } from '@/config';

jest.mock('@sentry/react-native', () => ({ init: jest.fn(), setUser: jest.fn() }));
jest.mock('@/api/client', () => ({ getDeviceId: jest.fn(() => Promise.resolve(null)) }));

describe('Sentry bez textu hledání', () => {
  it('odstraní query string z URL', () => {
    expect(stripQuery('https://cvm.vzdyonline.cz/api/books/search?query=moje%20kniha')).toBe('https://cvm.vzdyonline.cz/api/books/search');
    expect(stripQuery('/api/akce#x')).toBe('/api/akce');
    expect(stripQuery('/api/akce')).toBe('/api/akce');
    expect(stripQuery(undefined)).toBeUndefined();
  });
});

describe('kontakt na podporu', () => {
  it('bez proměnné prostředí je to veřejná adresa spolku', () => {
    expect(config.supportEmail).toBe('ctuvemeste.cz@gmail.com');
  });
});
