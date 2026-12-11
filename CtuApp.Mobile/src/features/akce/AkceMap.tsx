import { useEffect, useRef, useState } from 'react';
import { Linking, Modal, Platform, Pressable, ScrollView, View } from 'react-native';
import { Image } from 'expo-image';
import * as Location from 'expo-location';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import type { AkceDto } from '@/api/types';
import { Button, IconButton } from '@/components/Button';
import { Notice } from '@/components/Layout';
import { T } from '@/components/Text';
import { openUrl } from '@/lib/links';
import { useAppStore } from '@/state/app';
import { useTheme } from '@/theme/theme';
import { fonts, space } from '@/theme/tokens';
import { t } from '@/i18n/cs';
import { AkceDetailContent } from './components';
import { MapCanvas } from './MapCanvas';
import {
  CZ_CENTER,
  CZ_ZOOM,
  MAPY_COPYRIGHT_LINK,
  MAPY_COPYRIGHT_TEXT,
  MAPY_LOGO_LINK,
  MAPY_LOGO_URL,
  hasMapKey,
} from './mapStyle';

/**
 * Mapa akcí. Akce se zobrazí i bez povolené polohy – poloha jen pro tečku uživatele (F1).
 * Pohled mapy se pamatuje (F8). Pin otevře neprůhledný panel s detailem, zavírá se ✕ nebo stažením (B8).
 */
export function AkceMap({ akce }: { akce: AkceDto[]; onSelect?: (a: AkceDto) => void }) {
  const { scheme, c } = useTheme();
  const stored = useAppStore((s) => s.mapView);
  const setMapView = useAppStore((s) => s.setMapView);
  const [initialView] = useState(() => stored ?? { lng: CZ_CENTER[0], lat: CZ_CENTER[1], zoom: CZ_ZOOM });
  const [selected, setSelected] = useState<AkceDto | null>(null);
  const [location, setLocation] = useState<'unknown' | 'prompt' | 'later' | 'granted' | 'denied'>('unknown');
  const saveTimer = useRef<ReturnType<typeof setTimeout> | null>(null);

  useEffect(() => {
    if (Platform.OS === 'web') return;
    let cancelled = false;
    (async () => {
      try {
        // Systémové okno s žádostí o polohu se neukáže samo: nejdřív vysvětlení a klepnutí uživatele.
        const perm = await Location.getForegroundPermissionsAsync();
        if (!cancelled) setLocation(perm.granted ? 'granted' : perm.canAskAgain ? 'prompt' : 'denied');
      } catch {
        if (!cancelled) setLocation('denied');
      }
    })();
    return () => {
      cancelled = true;
    };
  }, []);

  const askLocation = async () => {
    try {
      const perm = await Location.requestForegroundPermissionsAsync();
      setLocation(perm.granted ? 'granted' : 'denied');
    } catch {
      setLocation('denied');
    }
  };

  return (
    <View style={{ flex: 1 }}>
      <MapCanvas
        akce={akce}
        dark={scheme === 'dark'}
        initialView={initialView}
        showUserLocation={location === 'granted'}
        onPinPress={setSelected}
        onViewChange={(v) => {
          if (saveTimer.current) clearTimeout(saveTimer.current);
          saveTimer.current = setTimeout(() => setMapView(v), 400);
        }}
      />

      <View style={{ position: 'absolute', top: 12, left: space.gutter, right: space.gutter, gap: 8 }} pointerEvents="box-none">
        {!hasMapKey() ? <Notice icon="map" text={t.akce.mapKeyMissing} /> : null}
        {location === 'prompt' ? (
          <View style={{ gap: 10, padding: 14, borderRadius: 12, borderWidth: 1, borderColor: c.line, backgroundColor: c.card }}>
            <T variant="h4">{t.akce.locationPromptTitle}</T>
            <T variant="small" color={c.inkMuted}>
              {t.akce.locationPromptText}
            </T>
            <Button small label={t.akce.locationPromptYes} onPress={askLocation} />
            <Button small variant="ghost" label={t.akce.locationPromptNo} onPress={() => setLocation('later')} />
          </View>
        ) : null}
        {location === 'denied' ? (
          <Notice icon="pin" text={`${t.akce.noLocationHint} → ${t.akce.openSettings}`} onPress={() => Linking.openSettings().catch(() => {})} />
        ) : null}
      </View>

      <MapyAttribution />

      <AkceSheet akce={selected} onClose={() => setSelected(null)} />
    </View>
  );
}

/** Povinná atribuce Mapy.com: klikací logo (→ mapy.com) a copyright (→ api.mapy.com/copyright) nad mapou. */
function MapyAttribution() {
  return (
    <View
      style={{ position: 'absolute', left: 8, right: 8, bottom: 8, flexDirection: 'row', alignItems: 'flex-end', justifyContent: 'space-between' }}
      pointerEvents="box-none"
    >
      <Pressable onPress={() => openUrl(MAPY_LOGO_LINK)} accessibilityRole="link" accessibilityLabel="Mapy.com">
        <Image source={{ uri: MAPY_LOGO_URL }} style={{ width: 100, height: 30 }} contentFit="contain" contentPosition="left" />
      </Pressable>
      <Pressable
        onPress={() => openUrl(MAPY_COPYRIGHT_LINK)}
        accessibilityRole="link"
        style={{ backgroundColor: 'rgba(255,255,255,0.85)', paddingHorizontal: 6, paddingVertical: 2, borderRadius: 4 }}
      >
        <T style={{ fontFamily: fonts.body, fontSize: 11, lineHeight: 14, color: '#000' }}>{MAPY_COPYRIGHT_TEXT}</T>
      </Pressable>
    </View>
  );
}

/** Neprůhledný panel s detailem akce přes celou výšku (žádné průsvitné okraje – B8). */
function AkceSheet({ akce, onClose }: { akce: AkceDto | null; onClose: () => void }) {
  const { c } = useTheme();
  const insets = useSafeAreaInsets();
  const [dragStart, setDragStart] = useState<number | null>(null);
  return (
    <Modal visible={!!akce} animationType="slide" onRequestClose={onClose} statusBarTranslucent>
      <View style={{ flex: 1, backgroundColor: c.sheet, paddingTop: insets.top }}>
        {/* Úchyt: stažením dolů zavřít */}
        <View
          onStartShouldSetResponder={() => true}
          onResponderGrant={(e) => setDragStart(e.nativeEvent.pageY)}
          onResponderRelease={(e) => {
            if (dragStart !== null && e.nativeEvent.pageY - dragStart > 60) onClose();
            setDragStart(null);
          }}
          style={{ height: 52, flexDirection: 'row', alignItems: 'center', paddingHorizontal: 8 }}
        >
          <View style={{ width: 48 }} />
          <View style={{ flex: 1, alignItems: 'center' }}>
            <View style={{ width: 44, height: 4, borderRadius: 2, backgroundColor: c.decor }} />
          </View>
          <IconButton icon="close" label={t.common.close} onPress={onClose} />
        </View>
        {akce ? (
          <ScrollView contentContainerStyle={{ paddingHorizontal: space.gutter, paddingBottom: 32 + insets.bottom }}>
            <AkceDetailContent akce={akce} />
          </ScrollView>
        ) : null}
      </View>
    </Modal>
  );
}
