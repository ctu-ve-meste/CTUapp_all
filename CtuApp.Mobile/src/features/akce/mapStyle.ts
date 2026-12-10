import type { StyleSpecification } from '@maplibre/maplibre-react-native';
import { config } from '@/config';

/** Střed ČR a výchozí zoom (celá republika). */
export const CZ_CENTER: [number, number] = [15.3386, 49.7439];
export const CZ_ZOOM = 6.2;

export const MAPY_LOGO_URL = 'https://api.mapy.com/img/api/logo.svg';
export const MAPY_LOGO_LINK = 'https://mapy.com/';
export const MAPY_COPYRIGHT_LINK = 'https://api.mapy.com/copyright';
export const MAPY_COPYRIGHT_TEXT = '© Seznam.cz a.s. a další';

export const hasMapKey = () => !!config.mapyApiKey;

/**
 * Rastrový styl MapLibre s dlaždicemi Mapy.com (mapset „basic“, běžné 256 px (rychlejší načítání než retina 256@2x)).
 * Ve světlém motivu barevná (šedotónová verze se uživateli nelíbila), v tmavém motivu ztlumená.
 * Atribuci a logo kreslíme vlastní vrstvou nad mapou (podmínky Mapy.com).
 */
export function mapyStyle(dark: boolean): StyleSpecification {
  const key = encodeURIComponent(config.mapyApiKey);
  const background = { id: 'bg', type: 'background' as const, paint: { 'background-color': dark ? '#111111' : '#F5F5F2' } };
  // Bez klíče dlaždice nenačítáme vůbec (jen pozadí + piny), místo opakovaných 401.
  if (!key) return { version: 8, sources: {}, layers: [background] };
  return {
    version: 8,
    sources: {
      mapy: {
        type: 'raster',
        tiles: [`https://api.mapy.com/v1/maptiles/basic/256/{z}/{x}/{y}?lang=cs&apikey=${key}`],
        tileSize: 256,
        minzoom: 0,
        maxzoom: 19,
      },
    },
    layers: [
      background,
      {
        id: 'mapy',
        type: 'raster',
        source: 'mapy',
        paint: dark
          ? { 'raster-saturation': -0.6, 'raster-brightness-max': 0.62, 'raster-contrast': 0.15 }
          : { 'raster-saturation': 0 },
      },
    ],
  };
}
