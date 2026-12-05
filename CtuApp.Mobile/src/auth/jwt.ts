/** Minimální dekódování payloadu JWT (bez ověření podpisu – jen pro exp a DeviceId). */
function base64UrlDecode(input: string): string {
  const b64 = input.replace(/-/g, '+').replace(/_/g, '/');
  const padded = b64 + '='.repeat((4 - (b64.length % 4)) % 4);
  if (typeof atob === 'function') return atob(padded);
  // Fallback bez atob
  const chars = 'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/=';
  let out = '';
  let i = 0;
  while (i < padded.length) {
    const e1 = chars.indexOf(padded[i++]);
    const e2 = chars.indexOf(padded[i++]);
    const e3 = chars.indexOf(padded[i++]);
    const e4 = chars.indexOf(padded[i++]);
    out += String.fromCharCode((e1 << 2) | (e2 >> 4));
    if (e3 !== 64) out += String.fromCharCode(((e2 & 15) << 4) | (e3 >> 2));
    if (e4 !== 64) out += String.fromCharCode(((e3 & 3) << 6) | e4);
  }
  return out;
}

export type JwtPayload = { exp?: number; DeviceId?: string; [k: string]: unknown };

export function decodeJwt(token: string): JwtPayload | null {
  try {
    const part = token.split('.')[1];
    if (!part) return null;
    return JSON.parse(base64UrlDecode(part)) as JwtPayload;
  } catch {
    return null;
  }
}

/** True, pokud token chybí, je nečitelný nebo vyprší do `marginMs` (výchozí 1 den). */
export function isTokenExpiring(token: string | null, nowMs = Date.now(), marginMs = 86_400_000): boolean {
  if (!token) return true;
  const exp = decodeJwt(token)?.exp;
  if (!exp) return true;
  return exp * 1000 - nowMs < marginMs;
}
