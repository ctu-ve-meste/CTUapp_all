import { useColorScheme } from 'react-native';
import { useAppStore } from '@/state/app';
import { dark, light, type Palette } from './tokens';

export type Theme = { scheme: 'light' | 'dark'; c: Palette };

/** Aktuální motiv podle volby uživatele (Auto / Světlý / Tmavý). */
export function useTheme(): Theme {
  const system = useColorScheme();
  const pref = useAppStore((s) => s.themePref);
  const scheme = pref === 'auto' ? (system === 'dark' ? 'dark' : 'light') : pref;
  return { scheme, c: scheme === 'dark' ? dark : light };
}
