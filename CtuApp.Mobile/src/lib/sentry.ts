import * as Sentry from '@sentry/react-native';
import * as Crypto from 'expo-crypto';
import { getDeviceId } from '@/api/client';
import { config } from '@/config';

let initialized = false;

const SENSITIVE = /^(authorization|cookie|set-cookie)$/i;

function scrubHeaders(headers: unknown): void {
  if (!headers || typeof headers !== 'object') return;
  for (const k of Object.keys(headers as Record<string, unknown>)) {
    if (SENSITIVE.test(k)) delete (headers as Record<string, unknown>)[k];
  }
}

/**
 * Sentry jen po souhlasu a jen s platným DSN (bez DSN se nic neinicializuje – B12).
 * Z událostí i breadcrumbs se odstraňují hlavičky Authorization/Cookie; uživatel = SHA-256 z deviceId.
 */
export async function initSentry(): Promise<void> {
  if (initialized || !config.sentryDsn) return;
  try {
    Sentry.init({
      dsn: config.sentryDsn,
      release: `cz.ctuvemeste.app@${config.appVersion}`,
      environment: config.appVariant,
      tracesSampleRate: 0.2,
      sendDefaultPii: false,
      beforeSend(event) {
        scrubHeaders(event.request?.headers);
        return event;
      },
      beforeBreadcrumb(crumb) {
        scrubHeaders((crumb.data as { headers?: unknown } | undefined)?.headers);
        if (crumb.data && typeof crumb.data === 'object') {
          delete (crumb.data as Record<string, unknown>).request_headers;
        }
        return crumb;
      },
    });
    initialized = true;
    const id = await getDeviceId();
    if (id) {
      const hash = await Crypto.digestStringAsync(Crypto.CryptoDigestAlgorithm.SHA256, id);
      Sentry.setUser({ id: hash });
    }
  } catch {
    // Chybná konfigurace Sentry nesmí shodit appku.
  }
}

export { Sentry };
