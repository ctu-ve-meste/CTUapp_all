import type { AkceDto } from '@/api/types';

export type MapPoint =
  | { type: 'pin'; id: string; akce: AkceDto; lng: number; lat: number }
  | { type: 'cluster'; id: string; items: AkceDto[]; lng: number; lat: number };

/** Web Mercator → pixely světa při daném zoomu (dlaždice 256 px). */
function project(lng: number, lat: number, zoom: number): [number, number] {
  const scale = 256 * 2 ** zoom;
  const x = ((lng + 180) / 360) * scale;
  const s = Math.sin((Math.max(-85, Math.min(85, lat)) * Math.PI) / 180);
  const y = (0.5 - Math.log((1 + s) / (1 - s)) / (4 * Math.PI)) * scale;
  return [x, y];
}

/**
 * Jednoduché shlukování do mřížky v pixelech (náhrada za 14×14 mřížku z MAUI).
 * Od zoomu `maxClusterZoom` výš vždy jednotlivé piny – i akce na stejném místě.
 * Nepotřebuje glyphy ve stylu mapy (rastrové dlaždice Mapy.com žádné nemají).
 */
export function clusterAkce(akce: AkceDto[], zoom: number, cellPx = 56, maxClusterZoom = 13): MapPoint[] {
  const valid = akce.filter((a) => Number.isFinite(a.lat) && Number.isFinite(a.lng) && !(a.lat === 0 && a.lng === 0));
  if (zoom >= maxClusterZoom) return valid.map((a) => ({ type: 'pin', id: `a${a.id}`, akce: a, lng: a.lng, lat: a.lat }));
  const z = Math.floor(zoom);
  const cells = new Map<string, AkceDto[]>();
  for (const a of valid) {
    const [x, y] = project(a.lng, a.lat, z);
    const key = `${Math.floor(x / cellPx)}:${Math.floor(y / cellPx)}`;
    const list = cells.get(key);
    if (list) list.push(a);
    else cells.set(key, [a]);
  }
  const out: MapPoint[] = [];
  for (const [key, items] of cells) {
    if (items.length === 1) {
      const a = items[0];
      out.push({ type: 'pin', id: `a${a.id}`, akce: a, lng: a.lng, lat: a.lat });
    } else {
      const lng = items.reduce((s, a) => s + a.lng, 0) / items.length;
      const lat = items.reduce((s, a) => s + a.lat, 0) / items.length;
      out.push({ type: 'cluster', id: `c${key}:${items.length}`, items, lng, lat });
    }
  }
  return out;
}

/** Hranice [západ, jih, východ, sever] pro přiblížení na shluk. */
export function boundsOf(items: AkceDto[]): [number, number, number, number] {
  const lngs = items.map((a) => a.lng);
  const lats = items.map((a) => a.lat);
  return [Math.min(...lngs), Math.min(...lats), Math.max(...lngs), Math.max(...lats)];
}
