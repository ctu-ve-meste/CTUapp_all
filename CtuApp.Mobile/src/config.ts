import Constants from 'expo-constants';

/** Konfigurace z prostředí (viz .env.example). Chybějící hodnoty nesmí appku shodit. */
const env = {
  apiUrl: process.env.EXPO_PUBLIC_API_URL,
  mapyApiKey: process.env.EXPO_PUBLIC_MAPY_API_KEY,
  sentryDsn: process.env.EXPO_PUBLIC_SENTRY_DSN,
};

export const config = {
  apiUrl: (env.apiUrl || 'https://cvm.vzdyonline.cz/api').replace(/\/+$/, ''),
  mapyApiKey: env.mapyApiKey || '',
  sentryDsn: env.sentryDsn || '',
  appVersion: Constants.expoConfig?.version ?? '0.0.0',
  appVariant: (Constants.expoConfig?.extra?.appVariant as string | undefined) ?? 'production',
  /** Kontakt na podporu (dočasně; až vznikne schránka podpory, změnit jen tady). */
  supportEmail: 'tobiasotta@ctuvemeste.cz',
  privacyUrl: 'https://www.ctuvemeste.cz/app/privacy-policy',
  tosUrl: 'https://www.ctuvemeste.cz/app/tos',
  /** Časové pásmo, ve kterém se počítá „den čtení“ v lokálním deníku. */
  timeZone: 'Europe/Prague',
  requestTimeoutMs: 10_000,
  /** Kratší timeout pro synchronizaci na pozadí (Deník se kreslí z lokálních dat). */
  backgroundSyncTimeoutMs: 4_000,
} as const;
