import * as Notifications from 'expo-notifications';
import { endpoints } from '@/api/endpoints';
import { useAppStore } from '@/state/app';
import { initNotifications, notificationsSupported } from './notifications';

const sleep = (ms: number) => new Promise((r) => setTimeout(r, ms));

async function sendToken(token: string): Promise<void> {
  if (useAppStore.getState().lastRegisteredPushToken === token) return;
  for (let attempt = 0; attempt < 3; attempt++) {
    try {
      // Backend (FirebaseAdmin) čeká nativní FCM token jako holý JSON string – kontrakt beze změny.
      await endpoints.registerPushToken(token);
      useAppStore.getState().setLastRegisteredPushToken(token);
      return;
    } catch {
      await sleep(2000 * (attempt + 1));
    }
  }
}

let started = false;

/**
 * Registrace push notifikací: nativní FCM token (getDevicePushTokenAsync, ne Expo push token)
 * → POST /api/device/register. Při změně tokenu se registruje znovu.
 * Bez google-services.json nebo bez sítě tiše selže – appka běží dál (B12).
 */
export async function startPushRegistration(): Promise<() => void> {
  if (!notificationsSupported || started) return () => {};
  started = true;
  await initNotifications();
  const sub = Notifications.addPushTokenListener((t) => {
    if (typeof t.data === 'string') sendToken(t.data).catch(() => {});
  });
  try {
    const { data } = await Notifications.getDevicePushTokenAsync();
    if (typeof data === 'string' && data) await sendToken(data);
  } catch {
    // FCM není nakonfigurované (chybí google-services.json) nebo nedostupné.
  }
  return () => {
    sub.remove();
    started = false;
  };
}
