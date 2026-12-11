import AsyncStorage from '@react-native-async-storage/async-storage';
import { queryClient } from '@/api/queryClient';
import { endpoints } from '@/api/endpoints';
import { KEYS, setSecure } from '@/auth/secureStorage';
import { useDenikStore } from '@/features/denik/store';
import { useSeznamkaStore } from '@/features/seznamka/store';
import { useAppStore } from '@/state/app';
import { normalizeTransferCode } from './code';

/**
 * Převezme identitu starého telefonu: uloží jeho deviceId a nový secret, zahodí lokální data
 * (deník, cache) a nechá je znovu načíst ze serveru. Souhlas a motiv zůstávají.
 */
export async function claimTransfer(rawCode: string): Promise<void> {
  const code = normalizeTransferCode(rawCode);
  if (!code) throw new Error('invalid-code');
  const result = await endpoints.claimTransferCode(code);
  await setSecure(KEYS.deviceId, result.deviceId);
  await setSecure(KEYS.deviceSecret, result.deviceSecret);
  await setSecure(KEYS.token, result.token);
  queryClient.clear();
  useDenikStore.getState().reset();
  useSeznamkaStore.getState().reset();
  useAppStore.getState().setLastRegisteredPushToken(null);
  await AsyncStorage.removeItem('ctu-denik').catch(() => {});
}
