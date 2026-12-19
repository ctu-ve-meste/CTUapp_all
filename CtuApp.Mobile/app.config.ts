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

// versionCode musí být vždy vyšší než poslední nahraný build (16 – předchozí Expo build, 15 – Expo testovací build, 14 – poslední MAUI).
const VERSION = '2.1.2';
const VERSION_CODE = 19;

const PACKAGE = IS_DEV_VARIANT ? 'cz.ctuvemeste.app.dev' : 'cz.ctuvemeste.app';

/**
 * google-services.json (Firebase/FCM) se použije jen když existuje A obsahuje klienta pro balíček, který se
 * právě builduje – jinak by build spadl („No matching client found“). Bez něj appka funguje, jen bez push.
 */
const googleServicesPath = process.env.GOOGLE_SERVICES_JSON ?? './google-services.json';
function googleServicesHasPackage(file: string, pkg: string): boolean {
  try {
    const json = JSON.parse(fs.readFileSync(path.resolve(__dirname, file), 'utf8')) as {
      client?: { client_info?: { android_client_info?: { package_name?: string } } }[];
    };
    return (json.client ?? []).some((c) => c.client_info?.android_client_info?.package_name === pkg);
  } catch {
    return false;
  }
}
const hasGoogleServices = googleServicesHasPackage(googleServicesPath, PACKAGE);
if (!hasGoogleServices && fs.existsSync(path.resolve(__dirname, googleServicesPath))) {
  console.warn(`[app.config] google-services.json neobsahuje klienta pro ${PACKAGE} – build bez push notifikací.`);
}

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
    package: PACKAGE,
    versionCode: VERSION_CODE,
    adaptiveIcon: {
      backgroundColor: '#000000',
      foregroundImage: './assets/android-icon-foreground.png',
      monochromeImage: './assets/android-icon-monochrome.png',
    },
    // google-services.json není v repu (FCM). Bez něj se appka sestaví, jen nefunguje push.
    ...(hasGoogleServices ? { googleServicesFile: googleServicesPath } : {}),
    permissions: [
      // Jen přibližná poloha: na tečku na mapě akcí stačí, přesná by v Play vyžadovala deklaraci.
      'android.permission.ACCESS_COARSE_LOCATION',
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
      // Reklamní ID (může přidat Firebase/Play services) – appka nemá reklamy ani analytiku.
      'com.google.android.gms.permission.AD_ID',
      // Poloha jen při používání (tečka na mapě), nikdy na pozadí.
      'android.permission.ACCESS_BACKGROUND_LOCATION',
      // Přesnou polohu přidává expo-location, appka ji nepotřebuje.
      'android.permission.ACCESS_FINE_LOCATION',
      // Připomínky nepotřebují přesné alarmy (expo-notifications bez nich plánuje nepřesně).
      'android.permission.SCHEDULE_EXACT_ALARM',
      'android.permission.USE_EXACT_ALARM',
      'android.permission.CAMERA',
      'android.permission.READ_PHONE_STATE',
      'android.permission.READ_MEDIA_IMAGES',
      'android.permission.READ_MEDIA_VIDEO',
      'android.permission.READ_MEDIA_AUDIO',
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
          // Google Play: od 31. 8. 2026 musí aktualizace cílit na API 36 (Android 16). Hodnoty odpovídají výchozím
          // v Expo SDK 58 / RN 0.88 – uvedené explicitně, aby se při upgradu nezměnily potichu (nikdy nesnižovat).
          targetSdkVersion: 36,
          compileSdkVersion: 37,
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
