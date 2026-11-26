import { Platform } from 'react-native';
import * as Notifications from 'expo-notifications';
import { AndroidImportance } from 'expo-notifications';
import { t } from '@/i18n/cs';

/** Kanál pro push z backendu (stejné ID jako v MAUI a v config pluginu – defaultChannel). */
export const PUSH_CHANNEL = 'default_channel';
export const REMINDER_CHANNEL = 'reading_reminders';

export const notificationsSupported = Platform.OS !== 'web';

let initialized = false;

/** Kanály + zobrazení notifikací i v popředí. Bezpečné volat opakovaně; nikdy nevyhazuje. */
export async function initNotifications(): Promise<void> {
  if (!notificationsSupported || initialized) return;
  initialized = true;
  try {
    Notifications.setNotificationHandler({
      handleNotification: async () => ({
        shouldShowBanner: true,
        shouldShowList: true,
        shouldPlaySound: false,
        shouldSetBadge: false,
      }),
    });
    if (Platform.OS === 'android') {
      await Notifications.setNotificationChannelAsync(PUSH_CHANNEL, {
        name: t.push.channelName,
        description: t.push.channelDescription,
        importance: AndroidImportance.HIGH,
      });
      await Notifications.setNotificationChannelAsync(REMINDER_CHANNEL, {
        name: t.push.reminderChannelName,
        description: t.push.reminderChannelDescription,
        importance: AndroidImportance.DEFAULT,
      });
    }
  } catch {
    // Notifikace nejsou kritické – appka musí běžet i bez nich.
  }
}

/** Zeptá se na oprávnění jen jednou (pokud už uživatel rozhodl, systém dialog nezobrazí). */
export async function ensureNotificationPermission(): Promise<boolean> {
  if (!notificationsSupported) return false;
  try {
    const current = await Notifications.getPermissionsAsync();
    if (current.granted) return true;
    if (!current.canAskAgain) return false;
    const req = await Notifications.requestPermissionsAsync();
    return req.granted;
  } catch {
    return false;
  }
}
