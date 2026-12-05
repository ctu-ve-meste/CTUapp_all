import * as Sentry from '@sentry/react-native';
import * as Crypto from 'expo-crypto';
import { getDeviceId } from '@/api/client';
import { config } from '@/config';

let initialized = false;

const SENSITIVE = /^(authorization|cookie|set-cookie)$/i;

/** Odstraní query string z URL – např. `/books/search?query=…` nesmí poslat do Sentry text hledání. */
export function stripQuery(url: unknown): unknown {
  if (typeof url !== 'string') return url;
  const i = url.search(/[?#]/);
  return i === -1 ? url : url.slice(0, i);
}

function scrubUrlFields(data: unknown): void {
  if (!data || typeof data !== 'object') return;
  const d = data as Record<string, unknown>;
  for (const k of ['url', 'http.url', 'to', 'from']) if (k in d) d[k] = stripQuery(d[k]);
  delete d['http.query'];
  delete d.query;
}

function scrubSpanDescription(desc: unknown): unknown {
  // např. „GET https://…/books/search?query=…“
  return typeof desc === 'string' ? desc.replace(/\?[^\s]*/g, '') : desc;
}

function scrubHeaders(headers: unknown): void {
  if (!headers || typeof headers !== 'object') return;
  for (const k of Object.keys(headers as Record<string, unknown>)) {
    if (SENSITIVE.test(k)) delete (headers as Record<string, unknown>)[k];
  }
}

/**
 * Sentry jen po souhlasu a jen s platným DSN (bez DSN se nic neinicializuje – B12).
 * Z událostí, breadcrumbs i spanů se odstraňují hlavičky Authorization/Cookie a query stringy URL
 * (text hledání); uživatel = SHA-256 z deviceId.
 */
export async function initSentry(): Promise<void> {
  if (!config.sentryDsn) return;
  if (initialized) {
    // Po smazání dat a novém souhlasu: nový deviceId → nový otisk.
    await setSentryUser();
    return;
  }
  try {
    Sentry.init({
      dsn: config.sentryDsn,
      release: `cz.ctuvemeste.app@${config.appVersion}`,
      environment: config.appVariant,
      tracesSampleRate: 0.2,
      sendDefaultPii: false,
      beforeSend(event) {
        scrubHeaders(event.request?.headers);
        if (event.request) {
          event.request.url = stripQuery(event.request.url) as string | undefined;
          delete event.request.query_string;
        }
        return event;
      },
      beforeSendTransaction(event) {
        if (event.request) {
          event.request.url = stripQuery(event.request.url) as string | undefined;
          delete event.request.query_string;
        }
        for (const span of event.spans ?? []) {
          span.description = scrubSpanDescription(span.description) as string | undefined;
          scrubUrlFields(span.data);
        }
        return event;
      },
      beforeBreadcrumb(crumb) {
        scrubHeaders((crumb.data as { headers?: unknown } | undefined)?.headers);
        if (crumb.data && typeof crumb.data === 'object') {
          delete (crumb.data as Record<string, unknown>).request_headers;
          scrubUrlFields(crumb.data);
        }
        return crumb;
      },
    });
    initialized = true;
    await setSentryUser();
  } catch {
    // Chybná konfigurace Sentry nesmí shodit appku.
  }
}

async function setSentryUser(): Promise<void> {
  try {
    const id = await getDeviceId();
    if (id) {
      const hash = await Crypto.digestStringAsync(Crypto.CryptoDigestAlgorithm.SHA256, id);
      Sentry.setUser({ id: hash });
    } else {
      Sentry.setUser(null);
    }
  } catch {
    // ignore
  }
}

/** Po smazání dat: další hlášení už nesmí nést otisk staré identity. */
export function clearSentryUser(): void {
  if (!initialized) return;
  try {
    Sentry.setUser(null);
  } catch {
    // ignore
  }
}

export { Sentry };
