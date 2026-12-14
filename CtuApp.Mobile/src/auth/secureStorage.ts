import { Platform } from 'react-native';
import * as SecureStore from 'expo-secure-store';

/**
 * Úložiště identity zařízení. Na Androidu expo-secure-store (Keystore).
 * Na webu (jen vývoj/náhled) secure store není, použije se localStorage.
 */
const isWeb = Platform.OS === 'web';

export const KEYS = {
  deviceId: 'AnonymousUserId',
  deviceSecret: 'DeviceSecret',
  token: 'DeviceJwtToken',
  /** Rozpracovaný přenos identity: { code, secret } – uloženo před odesláním, aby šel po výpadku dokončit. */
  pendingTransfer: 'PendingTransfer',
} as const;

export async function getSecure(key: string): Promise<string | null> {
  try {
    if (isWeb) return globalThis.localStorage?.getItem(key) ?? null;
    return await SecureStore.getItemAsync(key);
  } catch {
    return null;
  }
}

export async function setSecure(key: string, value: string): Promise<void> {
  if (isWeb) {
    globalThis.localStorage?.setItem(key, value);
    return;
  }
  await SecureStore.setItemAsync(key, value);
}

export async function deleteSecure(key: string): Promise<void> {
  try {
    if (isWeb) globalThis.localStorage?.removeItem(key);
    else await SecureStore.deleteItemAsync(key);
  } catch {
    // nic – mazání neexistující hodnoty
  }
}

export async function clearIdentity(): Promise<void> {
  await Promise.all(Object.values(KEYS).map(deleteSecure));
}
