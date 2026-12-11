const ALPHABET = /^[A-Z2-9]{10}$/;

/** Kód z klávesnice: velká písmena, bez mezer a pomlček. Vrací null, když tvar nesedí. */
export function normalizeTransferCode(input: string): string | null {
  const s = input.replace(/[^A-Za-z0-9]/g, '').toUpperCase();
  return ALPHABET.test(s) && !/[OILUV]/.test(s) ? s : null;
}

/** XXXXX-XXXXX pro zobrazení při psaní. */
export function formatTransferInput(input: string): string {
  const s = input.replace(/[^A-Za-z0-9]/g, '').toUpperCase().slice(0, 10);
  return s.length > 5 ? `${s.slice(0, 5)}-${s.slice(5)}` : s;
}
