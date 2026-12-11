import AsyncStorage from '@react-native-async-storage/async-storage';
import * as Crypto from 'expo-crypto';
import { queryClient } from '@/api/queryClient';
import { endpoints } from '@/api/endpoints';
import { ApiError, runIdentityChange } from '@/api/client';
import { KEYS, deleteSecure, getSecure, setSecure } from '@/auth/secureStorage';
import { useDenikStore } from '@/features/denik/store';
import { useSeznamkaStore } from '@/features/seznamka/store';
import { useAppStore } from '@/state/app';
import { normalizeTransferCode } from './code';

type Pending = { code: string; secret: string; at: number };

/** Kód platí 15 minut; starší rozpracovaný přenos už nemá smysl dokončovat. */
const PENDING_MAX_AGE_MS = 15 * 60 * 1000;

function randomSecret(): string {
  return Array.from(Crypto.getRandomBytes(64), (b) => b.toString(16).padStart(2, '0')).join('');
}

async function readPending(): Promise<Pending | null> {
  const raw = await getSecure(KEYS.pendingTransfer);
  if (!raw) return null;
  try {
    const p = JSON.parse(raw) as Partial<Pending>;
    return typeof p.code === 'string' && typeof p.secret === 'string' && typeof p.at === 'number'
      ? { code: p.code, secret: p.secret, at: p.at }
      : null;
  } catch {
    return null;
  }
}

/** Kód už server nikdy nepřijme (neplatný, vypršel, zakázaný) → rozpracovaný přenos se zahodí. */
function isDefinitiveRejection(e: unknown): boolean {
  return e instanceof ApiError && e.kind === 'http' && [400, 403, 404].includes(e.status);
}

/**
 * Dokončí přenos pod zámkem změny identity: server dostane kód i klientem zvolený secret a po úspěchu se
 * identita uloží najednou. Dokud není uložená celá, zůstává záznam o rozpracovaném přenosu (kód + secret)
 * a půjde ho po výpadku sítě nebo pádu appky bezpečně dokončit se stejným kódem (secret zná jen tento telefon).
 */
async function finish(pending: Pending): Promise<void> {
  await runIdentityChange(async () => {
    let result;
    try {
      result = await endpoints.claimTransferCode(pending.code, pending.secret);
    } catch (e) {
      if (isDefinitiveRejection(e)) await deleteSecure(KEYS.pendingTransfer);
      throw e;
    }
    // Starší server mohl vrátit vlastní secret; jinak platí ten náš.
    await setSecure(KEYS.deviceSecret, result.deviceSecret || pending.secret);
    await setSecure(KEYS.token, result.token);
    await setSecure(KEYS.deviceId, result.deviceId);
    await deleteSecure(KEYS.pendingTransfer);

    queryClient.clear();
    useDenikStore.getState().reset();
    useSeznamkaStore.getState().reset();
    useAppStore.getState().setLastRegisteredPushToken(null);
    await AsyncStorage.removeItem('ctu-denik').catch(() => {});
  });
}

/**
 * Převezme identitu starého telefonu: uloží jeho deviceId a nový secret, zahodí lokální data
 * (deník, cache) a nechá je znovu načíst ze serveru. Souhlas a motiv zůstávají.
 * Opakování se stejným kódem po výpadku použije stejný secret, takže ztracená odpověď přenos nezničí.
 */
export async function claimTransfer(rawCode: string): Promise<void> {
  const code = normalizeTransferCode(rawCode);
  if (!code) throw new Error('invalid-code');
  let pending = await readPending();
  if (!pending || pending.code !== code || Date.now() - pending.at > PENDING_MAX_AGE_MS) {
    pending = { code, secret: randomSecret(), at: Date.now() };
    await setSecure(KEYS.pendingTransfer, JSON.stringify(pending));
  }
  await finish(pending);
}

/** Při startu appky: dokončí přenos, který se přerušil (výpadek sítě, pád). Vrací true, když se přenos dokončil. */
export async function resumePendingTransfer(): Promise<boolean> {
  const pending = await readPending();
  if (!pending) return false;
  if (Date.now() - pending.at > PENDING_MAX_AGE_MS) {
    await deleteSecure(KEYS.pendingTransfer);
    return false;
  }
  try {
    await finish(pending);
    return true;
  } catch {
    return false; // zkusí se příště; definitivní odmítnutí záznam smazalo
  }
}
