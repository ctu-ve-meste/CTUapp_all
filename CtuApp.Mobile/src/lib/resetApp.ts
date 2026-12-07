import AsyncStorage from '@react-native-async-storage/async-storage';
import * as Notifications from 'expo-notifications';
import { queryClient } from '@/api/queryClient';
import { clearIdentity } from '@/auth/secureStorage';
import { useDenikStore } from '@/features/denik/store';
import { useSeznamkaStore } from '@/features/seznamka/store';
import { useAppStore } from '@/state/app';
import { notificationsSupported } from './notifications';
import { clearSentryUser } from './sentry';

/**
 * Po smazání dat na serveru vyčistí i telefon (F5): identita v SecureStore (nový deviceId =
 * nová anonymní identita), cache, lokální deník, naplánované připomínky. Appka se nevypíná –
 * reset souhlasu ji vrátí na obrazovku souhlasu.
 */
export async function resetApp(): Promise<void> {
  await clearIdentity();
  clearSentryUser();
  queryClient.clear();
  useDenikStore.getState().reset();
  useSeznamkaStore.getState().reset();
  if (notificationsSupported) await Notifications.cancelAllScheduledNotificationsAsync().catch(() => {});
  await AsyncStorage.clear().catch(() => {});
  useAppStore.getState().reset();
}
