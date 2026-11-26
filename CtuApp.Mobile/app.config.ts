/// <reference types="node" />
import fs from 'node:fs';
import path from 'node:path';
import type { ConfigContext, ExpoConfig } from 'expo/config';

/**
 * Konfigurace appky. Varianta „development“ (APP_VARIANT=development) má vlastní applicationId,
 * aby šla nainstalovat vedle produkční appky z Play Store.
 *
 * Tajné hodnoty se sem nepíšou – čtou se z prostředí (.env.local / GitHub Secrets), viz .env.example.
 */
const IS_DEV_VARIANT = process.env.APP_VARIANT === 'development';

// versionCode musí být vždy vyšší než poslední vydaná MAUI verze (14).
const VERSION = '2.0.0';
const VERSION_CODE = 15;

const googleServicesPath = process.env.GOOGLE_SERVICES_JSON ?? './google-services.json';
const hasGoogleServices = fs.existsSync(path.resolve(__dirname, googleServicesPath));

export default ({ config }: ConfigContext): ExpoConfig => ({
  ...config,
  name: IS_DEV_VARIANT ? 'Čtu (DEV)' : 'Knižní seznamka a deník',
  slug: 'ctuapp',
  scheme: 'ctuapp',
  version: VERSION,
  orientation: 'portrait',
  icon: './assets/icon.png',
  userInterfaceStyle: 'automatic',
  backgroundColor: '#000000',
  android: {
    package: IS_DEV_VARIANT ? 'cz.ctuvemeste.app.dev' : 'cz.ctuvemeste.app',
    versionCode: VERSION_CODE,
    adaptiveIcon: {
      backgroundColor: '#000000',
      foregroundImage: './assets/android-icon-foreground.png',
      monochromeImage: './assets/android-icon-monochrome.png',
    },
    // google-services.json není v repu (FCM). Bez něj se appka sestaví, jen nefunguje push.
    ...(hasGoogleServices ? { googleServicesFile: googleServicesPath } : {}),
    permissions: [
      'android.permission.ACCESS_COARSE_LOCATION',
      'android.permission.ACCESS_FINE_LOCATION',
      'android.permission.POST_NOTIFICATIONS',
    ],
    // Oprávnění, která přidávají knihovny, ale appka je nepotřebuje (Play – zabezpečení dat).
    blockedPermissions: [
      'android.permission.RECORD_AUDIO',
      'android.permission.SYSTEM_ALERT_WINDOW',
      'android.permission.READ_EXTERNAL_STORAGE',
      'android.permission.WRITE_EXTERNAL_STORAGE',
      // expo-secure-store je přidává kvůli biometrii, kterou appka nepoužívá
      'android.permission.USE_BIOMETRIC',
      'android.permission.USE_FINGERPRINT',
    ],
    predictiveBackGestureEnabled: false,
  },
  web: {
    favicon: './assets/favicon.png',
    bundler: 'metro',
    output: 'single',
  },
  plugins: [
    'expo-router',
    'expo-secure-store',
    'expo-web-browser',
    'expo-mail-composer',
    'expo-font',
    'expo-image',
    [
      'expo-splash-screen',
      {
        backgroundColor: '#000000',
        image: './assets/splash-icon.png',
        imageWidth: 160,
      },
    ],
    [
      'expo-notifications',
      {
        icon: './assets/notification-icon.png',
        color: '#FFE95A',
        defaultChannel: 'default_channel',
      },
    ],
    [
      'expo-location',
      {
        locationWhenInUsePermission: 'Poloha slouží jen k zobrazení tvé pozice na mapě akcí.',
      },
    ],
    '@maplibre/maplibre-react-native',
    '@sentry/react-native/expo',
    './plugins/withReleaseSigning',
    [
      'expo-build-properties',
      {
        android: {
          minSdkVersion: 24,
        },
      },
    ],
  ],
  experiments: {
    typedRoutes: true,
  },
  extra: {
    appVariant: IS_DEV_VARIANT ? 'development' : 'production',
  },
});
