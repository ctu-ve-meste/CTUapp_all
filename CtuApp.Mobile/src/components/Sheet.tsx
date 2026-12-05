import type { ReactNode } from 'react';
import { Modal, Pressable, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { useTheme } from '@/theme/theme';
import { space } from '@/theme/tokens';

/** Jednoduchý neprůhledný spodní panel přes Modal (výběr stavu apod.). Zavírá se klepnutím mimo. */
export function Sheet({ visible, onClose, children }: { visible: boolean; onClose: () => void; children: ReactNode }) {
  const { c } = useTheme();
  const insets = useSafeAreaInsets();
  return (
    <Modal visible={visible} transparent animationType="slide" onRequestClose={onClose} statusBarTranslucent>
      <Pressable style={{ flex: 1, backgroundColor: 'rgba(0,0,0,0.5)' }} onPress={onClose} accessibilityLabel="Zavřít" />
      <View
        style={{
          backgroundColor: c.sheet,
          borderTopLeftRadius: 20,
          borderTopRightRadius: 20,
          paddingHorizontal: space.gutter,
          paddingTop: 12,
          paddingBottom: 20 + insets.bottom,
          gap: 8,
        }}
      >
        <View style={{ alignSelf: 'center', width: 44, height: 4, borderRadius: 2, backgroundColor: c.decor, marginBottom: 8 }} />
        {children}
      </View>
    </Modal>
  );
}
