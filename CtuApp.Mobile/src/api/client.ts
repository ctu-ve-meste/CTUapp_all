import * as Crypto from 'expo-crypto';
import { config } from '@/config';
import { KEYS, getSecure, setSecure, deleteSecure } from '@/auth/secureStorage';
import { decodeJwt, isTokenExpiring } from '@/auth/jwt';
import type { RegisterResponse } from './types';

export type ApiErrorKind = 'network' | 'timeout' | 'http';

export class ApiError extends Error {
  constructor(
    public kind: ApiErrorKind,
    public status = 0,
    message = '',
    public retryAfterSec?: number,
  ) {
    super(message || `${kind}${status ? ` ${status}` : ''}`);
    this.name = 'ApiError';
  }
}

type RequestOptions = {
  method?: 'GET' | 'POST' | 'PUT' | 'DELETE';
  /** Tělo se serializuje do JSON (i holý string – backend /device/register to tak chce). */
  body?: unknown;
  /** Výchozí true: přidá JWT a při 401 jednou obnoví registraci a zopakuje požadavek. */
  auth?: boolean;
  timeoutMs?: number;
};

async function rawFetch(path: string, opts: RequestOptions, token: string | null): Promise<Response> {
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), opts.timeoutMs ?? config.requestTimeoutMs);
  const headers: Record<string, string> = { Accept: 'application/json' };
  if (opts.body !== undefined) headers['Content-Type'] = 'application/json';
  if (token) headers.Authorization = `Bearer ${token}`;
  try {
    return await fetch(`${config.apiUrl}${path}`, {
      method: opts.method ?? 'GET',
      headers,
      body: opts.body !== undefined ? JSON.stringify(opts.body) : undefined,
      signal: controller.signal,
    });
  } catch (e) {
    if (controller.signal.aborted) throw new ApiError('timeout');
    throw new ApiError('network', 0, e instanceof Error ? e.message : String(e));
  } finally {
    clearTimeout(timer);
  }
}

async function parse<T>(res: Response): Promise<T> {
  const text = await res.text();
  if (!text) return undefined as T;
  try {
    return JSON.parse(text) as T;
  } catch {
    return text as T;
  }
}

async function toError(res: Response): Promise<ApiError> {
  let msg = '';
  try {
    msg = await res.text();
  } catch {
    // ignore
  }
  const retry = Number(res.headers.get('Retry-After'));
  return new ApiError('http', res.status, msg.slice(0, 200), Number.isFinite(retry) && retry > 0 ? retry : undefined);
}

// ---------------------------------------------------------------- auth ---

let inflight: Promise<string> | null = null;

async function getOrCreateDeviceId(): Promise<string> {
  let id = await getSecure(KEYS.deviceId);
  if (!id) {
    id = Crypto.randomUUID();
    await setSecure(KEYS.deviceId, id);
  }
  return id;
}

async function register(): Promise<string> {
  const deviceId = await getOrCreateDeviceId();
  const deviceSecret = await getSecure(KEYS.deviceSecret);
  const res = await rawFetch('/auth/register', { method: 'POST', body: { deviceId, deviceSecret }, auth: false }, null);

  if (res.status === 401) {
    // Identita je rozbitá (chybí/nesedí secret, např. po přeinstalaci se zálohou).
    // Bez nové identity by se appka nikdy nepřihlásila → začneme znovu s novým deviceId.
    await deleteSecure(KEYS.deviceId);
    await deleteSecure(KEYS.deviceSecret);
    await deleteSecure(KEYS.token);
    const fresh = await getOrCreateDeviceId();
    const retry = await rawFetch('/auth/register', { method: 'POST', body: { deviceId: fresh }, auth: false }, null);
    if (!retry.ok) throw await toError(retry);
    return storeRegistration(await parse<RegisterResponse>(retry));
  }
  if (!res.ok) throw await toError(res);
  return storeRegistration(await parse<RegisterResponse>(res));
}

async function storeRegistration(data: RegisterResponse): Promise<string> {
  if (data.deviceSecret) await setSecure(KEYS.deviceSecret, data.deviceSecret);
  await setSecure(KEYS.token, data.token);
  return data.token;
}

/**
 * Vrátí platný JWT. Backend nemá refresh endpoint – „obnova“ = znovu POST /auth/register
 * s deviceSecret, když token vyprší do 1 dne. Single-flight: souběžné požadavky čekají na jednu registraci.
 */
export async function ensureToken(force = false): Promise<string> {
  if (!force) {
    const token = await getSecure(KEYS.token);
    if (token && !isTokenExpiring(token)) return token;
  }
  if (!inflight) {
    inflight = register().finally(() => {
      inflight = null;
    });
  }
  return inflight;
}

export async function getDeviceId(): Promise<string | null> {
  return getSecure(KEYS.deviceId);
}

/** Datum vypršení přihlášení (jen `exp` z JWT – samotný token se nikam neposílá ani nezobrazuje). */
export async function getTokenExpiry(): Promise<Date | null> {
  const token = await getSecure(KEYS.token);
  const exp = token ? decodeJwt(token)?.exp : undefined;
  return exp ? new Date(exp * 1000) : null;
}

// ------------------------------------------------------------- request ---

export async function api<T>(path: string, opts: RequestOptions = {}): Promise<T> {
  const useAuth = opts.auth !== false;
  let token = useAuth ? await ensureToken() : null;
  let res = await rawFetch(path, opts, token);
  if (useAuth && res.status === 401) {
    token = await ensureToken(true);
    res = await rawFetch(path, opts, token);
  }
  if (!res.ok) throw await toError(res);
  return parse<T>(res);
}

/** Uživatelsky srozumitelná zpráva k chybě. */
export function isServerUnavailable(e: unknown): boolean {
  return e instanceof ApiError && (e.kind !== 'http' || e.status >= 500);
}
