import { useMemo, useRef, useState } from 'react';
import { View } from 'react-native';
import { Camera, Map, Marker, NativeUserLocation, type CameraRef } from '@maplibre/maplibre-react-native';
import { boundsOf, clusterAkce } from './cluster';
import { mapyStyle } from './mapStyle';
import { ClusterView, PinView } from './MapMarkers';
import type { MapCanvasProps } from './MapCanvas.types';

/** Nativní mapa: MapLibre + rastrové dlaždice Mapy.com, piny a shluky jako RN view. */
export function MapCanvas({ akce, dark, initialView, showUserLocation, onPinPress, onViewChange }: MapCanvasProps) {
  const camera = useRef<CameraRef>(null);
  const [zoom, setZoom] = useState(initialView.zoom);
  const style = useMemo(() => mapyStyle(dark), [dark]);
  const points = useMemo(() => clusterAkce(akce, zoom), [akce, zoom]);

  // Piny jsou nativní RN view nad mapou a Android je jinak kreslí i mimo ni (přes záhlaví), proto ořez.
  return (
    <View style={{ flex: 1, overflow: 'hidden' }} collapsable={false}>
      <Map
        style={{ flex: 1 }}
        mapStyle={style}
        logo={false}
        attribution={false}
        compass={false}
        touchPitch={false}
        onRegionDidChange={(e) => {
          const { center, zoom: z } = e.nativeEvent;
          setZoom(z);
          onViewChange({ lng: center[0], lat: center[1], zoom: z });
        }}
      >
        <Camera ref={camera} initialViewState={{ center: [initialView.lng, initialView.lat], zoom: initialView.zoom }} />
        {showUserLocation ? <NativeUserLocation /> : null}
        {points.map((p) =>
          p.type === 'pin' ? (
            <Marker key={p.id} id={p.id} lngLat={[p.lng, p.lat]} anchor="bottom" onPress={() => onPinPress(p.akce)}>
              <PinView rocnik={p.akce.rocnik} />
            </Marker>
          ) : (
            <Marker
              key={p.id}
              id={p.id}
              lngLat={[p.lng, p.lat]}
              anchor="center"
              onPress={() => camera.current?.fitBounds(boundsOf(p.items), { padding: { top: 80, bottom: 80, left: 80, right: 80 }, duration: 500 })}
            >
              <ClusterView count={p.items.length} />
            </Marker>
          ),
        )}
      </Map>
    </View>
  );
}
