import { useEffect, useMemo, useRef, useState } from 'react';
import { View } from 'react-native';
import { createRoot, type Root } from 'react-dom/client';
import { Map as MLMap, Marker as MLMarker } from 'maplibre-gl';
import 'maplibre-gl/dist/maplibre-gl.css';
import { boundsOf, clusterAkce } from './cluster';
import { mapyStyle } from './mapStyle';
import { ClusterView, PinView } from './MapMarkers';
import type { MapCanvasProps } from './MapCanvas.types';

/** Webová varianta (náhled/vývoj): maplibre-gl se stejným stylem a stejnými piny. */
export function MapCanvas({ akce, dark, initialView, showUserLocation: _ignored, onPinPress, onViewChange }: MapCanvasProps) {
  const container = useRef<HTMLDivElement | null>(null);
  const map = useRef<MLMap | null>(null);
  const markers = useRef<{ m: MLMarker; root: Root }[]>([]);
  const [zoom, setZoom] = useState(initialView.zoom);
  const cb = useRef({ onPinPress, onViewChange });
  useEffect(() => {
    cb.current = { onPinPress, onViewChange };
  }, [onPinPress, onViewChange]);

  useEffect(() => {
    if (!container.current) return;
    const m = new MLMap({
      container: container.current,
      style: mapyStyle(dark),
      center: [initialView.lng, initialView.lat],
      zoom: initialView.zoom,
      attributionControl: false,
      pitchWithRotate: false,
    });
    m.on('moveend', () => {
      const c = m.getCenter();
      setZoom(m.getZoom());
      cb.current.onViewChange({ lng: c.lng, lat: c.lat, zoom: m.getZoom() });
    });
    map.current = m;
    return () => {
      m.remove();
      map.current = null;
    };
    // Mapa se vytváří jednou; styl se mění v dalším efektu.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  useEffect(() => {
    map.current?.setStyle(mapyStyle(dark));
  }, [dark]);

  const points = useMemo(() => clusterAkce(akce, zoom), [akce, zoom]);

  useEffect(() => {
    const m = map.current;
    if (!m) return;
    markers.current.forEach(({ m: mk, root }) => {
      mk.remove();
      setTimeout(() => root.unmount(), 0);
    });
    markers.current = points.map((p) => {
      const el = document.createElement('div');
      el.style.cursor = 'pointer';
      const root = createRoot(el);
      root.render(p.type === 'pin' ? <PinView rocnik={p.akce.rocnik} /> : <ClusterView count={p.items.length} />);
      el.addEventListener('click', (e) => {
        e.stopPropagation();
        if (p.type === 'pin') cb.current.onPinPress(p.akce);
        else m.fitBounds(boundsOf(p.items), { padding: 80, duration: 500 });
      });
      const mk = new MLMarker({ element: el, anchor: p.type === 'pin' ? 'bottom' : 'center' }).setLngLat([p.lng, p.lat]).addTo(m);
      return { m: mk, root };
    });
  }, [points]);

  return (
    <View style={{ flex: 1 }}>
      <div ref={container} style={{ position: 'absolute', inset: 0 }} />
    </View>
  );
}
