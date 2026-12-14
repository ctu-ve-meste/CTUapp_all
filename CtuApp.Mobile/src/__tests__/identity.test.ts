/**
 * Bezpečnostní scénáře klienta kolem změny identity (audit SEC-08, SEC-09; T24–T28):
 * opožděné přihlášení nepřepíše novou identitu, zápis se nikdy neopakuje pod jiným DeviceId,
 * přerušený přenos jde dokončit a výpadek zápisu do SecureStore nezanechá smíšenou identitu.
 */
const mockStore = new Map<string, string>();
let mockFailSetKey: string | null = null;

jest.mock('@/auth/secureStorage', () => ({
  KEYS: { deviceId: 'AnonymousUserId', deviceSecret: 'DeviceSecret', token: 'DeviceJwtToken', pendingTransfer: 'PendingTransfer' },
  getSecure: jest.fn(async (k: string) => mockStore.get(k) ?? null),
  setSecure: jest.fn(async (k: string, v: string) => {
    if (mockFailSetKey === k) {
      mockFailSetKey = null;
      throw new Error('SecureStore selhal');
    }
    mockStore.set(k, v);
  }),
  deleteSecure: jest.fn(async (k: string) => void mockStore.delete(k)),
}));
jest.mock('expo-crypto', () => ({
  randomUUID: jest.fn(() => `uuid-${Math.random().toString(16).slice(2)}`),
  getRandomBytes: jest.fn((n: number) => new Uint8Array(n).fill(171)),
}));
jest.mock('@/api/queryClient', () => ({ queryClient: { clear: jest.fn() } }));
jest.mock('@/features/denik/store', () => ({ useDenikStore: { getState: () => ({ reset: jest.fn() }) } }));
jest.mock('@/features/seznamka/store', () => ({ useSeznamkaStore: { getState: () => ({ reset: jest.fn() }) } }));
jest.mock('@/state/app', () => ({ useAppStore: { getState: () => ({ setLastRegisteredPushToken: jest.fn() }) } }));
jest.mock('@react-native-async-storage/async-storage', () => ({ removeItem: jest.fn(async () => {}) }));

/* eslint-disable import/first -- importy musí být za jest.mock */
import { api, ensureToken, getIdentityGeneration, isIdentityChanged, runIdentityChange } from '@/api/client';
import { claimTransfer, resumePendingTransfer } from '@/features/transfer/claim';

// Token, který nevyprší (isTokenExpiring čte exp).
const jwt = (n: string) => {
  const b64 = (o: object) => Buffer.from(JSON.stringify(o)).toString('base64url');
  return `${b64({ alg: 'none' })}.${b64({ exp: Math.floor(Date.now() / 1000) + 10 * 86400, n })}.sig`;
};
const json = (status: number, body?: unknown) =>
  ({ ok: status >= 200 && status < 300, status, headers: { get: () => null }, text: async () => (body === undefined ? '' : JSON.stringify(body)) }) as unknown as Response;

type Handler = (url: string, init: RequestInit) => Promise<Response> | Response;
const calls: { url: string; method: string; body?: unknown }[] = [];
function mockFetch(handler: Handler) {
  (global as unknown as { fetch: unknown }).fetch = jest.fn(async (url: string, init: RequestInit) => {
    calls.push({ url, method: init.method ?? 'GET', body: init.body ? JSON.parse(init.body as string) : undefined });
    return handler(url, init);
  });
}
const deferred = <T,>() => {
  let resolve!: (v: T) => void;
  const promise = new Promise<T>((r) => (resolve = r));
  return { promise, resolve };
};

beforeEach(() => {
  mockStore.clear();
  calls.length = 0;
  mockFailSetKey = null;
});

describe('opožděné přihlášení (T24)', () => {
  it('odpověď registrace, která dorazí po změně identity, nepřepíše novou identitu', async () => {
    mockStore.set('AnonymousUserId', 'stary');
    mockStore.set('DeviceSecret', 'stary-secret');
    const late = deferred<Response>();
    mockFetch((url) => (url.endsWith('/auth/register') ? late.promise : json(200, {})));

    const registering = ensureToken(true).catch((e) => e);
    await Promise.resolve();
    // Mezitím proběhne přenos (nová identita se uloží).
    mockStore.set('AnonymousUserId', 'novy');
    mockStore.set('DeviceSecret', 'novy-secret');
    mockStore.set('DeviceJwtToken', 'novy-token');
    await runIdentityChange(async () => {});
    late.resolve(json(200, { token: 'opozdeny-token', deviceSecret: 'opozdeny-secret' }));

    expect(isIdentityChanged(await registering)).toBe(true);
    expect(mockStore.get('DeviceJwtToken')).toBe('novy-token');
    expect(mockStore.get('DeviceSecret')).toBe('novy-secret');
  });
});

describe('401 při zápisu (T28)', () => {
  it('po neplatném secretu vznikne nová identita, ale původní zápis se pod ní neopakuje', async () => {
    mockStore.set('AnonymousUserId', 'stary');
    mockStore.set('DeviceSecret', 'neplatny');
    mockStore.set('DeviceJwtToken', jwt('stary'));
    mockFetch((url, init) => {
      if (url.endsWith('/auth/register')) {
        const body = JSON.parse(init.body as string);
        return body.deviceSecret ? json(401) : json(200, { token: jwt('novy'), deviceSecret: 'novy-secret' });
      }
      return json(401);
    });

    const err = await api('/userbooks/add?bookId=1', { method: 'POST' }).catch((e) => e);
    expect(isIdentityChanged(err)).toBe(true);
    expect(calls.filter((c) => c.url.includes('/userbooks/add'))).toHaveLength(1); // zápis se neopakoval
    expect(mockStore.get('AnonymousUserId')).not.toBe('stary'); // identita se změnila (starý telefon po přenosu)
  });

  it('obnova tokenu STEJNÉ identity zápis zopakuje (jen jednou)', async () => {
    mockStore.set('AnonymousUserId', 'stejny');
    mockStore.set('DeviceSecret', 'platny');
    mockStore.set('DeviceJwtToken', jwt('stary-token'));
    let first = true;
    mockFetch((url) => {
      if (url.endsWith('/auth/register')) return json(200, { token: jwt('obnoveny') });
      if (first) {
        first = false;
        return json(401);
      }
      return json(200, {});
    });
    await expect(api('/userbooks/add?bookId=1', { method: 'POST' })).resolves.toEqual({});
    expect(calls.filter((c) => c.url.includes('/userbooks/add'))).toHaveLength(2);
    expect(mockStore.get('AnonymousUserId')).toBe('stejny');
  });
});

describe('synchronizace a přenos (T25)', () => {
  it('odpověď požadavku, který začal před změnou identity, se zahodí', async () => {
    mockStore.set('AnonymousUserId', 'stary');
    mockStore.set('DeviceJwtToken', jwt('stary'));
    const slow = deferred<Response>();
    mockFetch(() => slow.promise);
    const gen = getIdentityGeneration();
    const pending = api('/userstreak/history', { generation: gen }).catch((e) => e);
    await Promise.resolve();
    await runIdentityChange(async () => {});
    slow.resolve(json(200, [{ day: '2026-12-01' }]));
    expect(isIdentityChanged(await pending)).toBe(true);
  });

  it('požadavek s generací z doby před změnou se vůbec neodešle', async () => {
    mockStore.set('DeviceJwtToken', jwt('x'));
    mockFetch(() => json(200, {}));
    const gen = getIdentityGeneration();
    await runIdentityChange(async () => {});
    const err = await api('/userstreak/history/import', { method: 'POST', body: {}, generation: gen }).catch((e) => e);
    expect(isIdentityChanged(err)).toBe(true);
    expect(calls).toHaveLength(0);
  });
});

describe('přenos na nový telefon (T26, T27)', () => {
  const ok = { deviceId: 'prenesene-id', token: jwt('novy') };

  it('ztracená odpověď: opakování se stejným kódem použije stejný secret a dokončí přenos', async () => {
    let attempt = 0;
    mockFetch(() => {
      attempt++;
      if (attempt === 1) throw new Error('síť');
      return json(200, ok);
    });
    await expect(claimTransfer('ABCDE-FGHJK')).rejects.toBeTruthy();
    const pending = JSON.parse(mockStore.get('PendingTransfer')!);
    expect(mockStore.get('AnonymousUserId')).toBeUndefined(); // identita se nezměnila

    await claimTransfer('ABCDE-FGHJK');
    const bodies = calls.filter((c) => c.url.endsWith('/transfer/claim')).map((c) => c.body as { code: string; deviceSecret: string });
    expect(bodies).toHaveLength(2);
    expect(bodies[1].deviceSecret).toBe(bodies[0].deviceSecret);
    expect(bodies[0].deviceSecret).toBe(pending.secret);
    expect(mockStore.get('AnonymousUserId')).toBe('prenesene-id');
    expect(mockStore.get('DeviceSecret')).toBe(pending.secret);
    expect(mockStore.has('PendingTransfer')).toBe(false);
  });

  it('selhání zápisu do SecureStore nezanechá ztracený přenos: po startu se dokončí', async () => {
    mockFetch(() => json(200, ok));
    mockFailSetKey = 'DeviceJwtToken';
    await expect(claimTransfer('ABCDE-FGHJK')).rejects.toBeTruthy();
    expect(mockStore.has('PendingTransfer')).toBe(true); // záznam zůstal
    expect(mockStore.get('AnonymousUserId')).toBeUndefined(); // deviceId se píše jako poslední

    await expect(resumePendingTransfer()).resolves.toBe(true);
    expect(mockStore.get('AnonymousUserId')).toBe('prenesene-id');
    expect(mockStore.get('DeviceJwtToken')).toBe(ok.token);
    expect(mockStore.has('PendingTransfer')).toBe(false);
  });

  it('server kód odmítne (404): rozpracovaný přenos se zahodí a identita zůstane', async () => {
    mockStore.set('AnonymousUserId', 'puvodni');
    mockFetch(() => json(404, 'Kód neplatí'));
    await expect(claimTransfer('ABCDE-FGHJK')).rejects.toBeTruthy();
    expect(mockStore.has('PendingTransfer')).toBe(false);
    expect(mockStore.get('AnonymousUserId')).toBe('puvodni');
  });

  it('starý rozpracovaný přenos (po 15 minutách) se nedokončuje', async () => {
    mockStore.set('PendingTransfer', JSON.stringify({ code: 'ABCDEFGHJK', secret: 'a'.repeat(128), at: Date.now() - 16 * 60 * 1000 }));
    mockFetch(() => json(200, ok));
    await expect(resumePendingTransfer()).resolves.toBe(false);
    expect(calls).toHaveLength(0);
    expect(mockStore.has('PendingTransfer')).toBe(false);
  });
});
