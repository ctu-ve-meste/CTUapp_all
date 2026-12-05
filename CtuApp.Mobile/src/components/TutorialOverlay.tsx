import type { ReactNode } from 'react';
import { Modal, ScrollView, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { fixed, fonts } from '@/theme/tokens';
import { useAppStore, type TutorialKey } from '@/state/app';
import { t } from '@/i18n/cs';
import { T } from './Text';
import { Button } from './Button';
import { Icon, type IconName } from './Icon';

/**
 * Tutoriál přes celou obrazovku. Rozhoduje se synchronně z lokálního stavu
 * (store je hydratovaný před vykreslením) – žádné čekání na síť (BUGS B2).
 */
export function TutorialOverlay({
  id,
  icon,
  kicker,
  title,
  text,
  note,
  extra,
  onDismiss,
}: {
  id: TutorialKey;
  icon: IconName;
  kicker: string;
  title: string;
  text: string;
  note?: string;
  extra?: ReactNode;
  /** Po „Rozumím“ (např. nabídka připomínky po tutoriálu Deníku). */
  onDismiss?: () => void;
}) {
  const seen = useAppStore((s) => !!s.seenTutorials[id]);
  const markSeen = useAppStore((s) => s.markTutorialSeen);
  const insets = useSafeAreaInsets();
  if (seen) return null;
  const dismiss = () => {
    markSeen(id);
    onDismiss?.();
  };

  return (
    <Modal transparent animationType="fade" statusBarTranslucent onRequestClose={dismiss}>
      <View style={{ flex: 1, backgroundColor: fixed.scrim }}>
        <ScrollView
          contentContainerStyle={{
            flexGrow: 1,
            justifyContent: 'center',
            paddingHorizontal: 28,
            paddingTop: 48 + insets.top,
            paddingBottom: 48 + insets.bottom,
            gap: 16,
          }}
        >
          <View
            style={{
              width: 72,
              height: 72,
              borderRadius: 36,
              backgroundColor: fixed.accent,
              alignItems: 'center',
              justifyContent: 'center',
            }}
          >
            <Icon name={icon} color={fixed.onAccent} size={30} />
          </View>
          <T variant="kicker" color={fixed.accent}>
            {kicker}
          </T>
          <T variant="h1" color={fixed.white} accessibilityRole="header">
            {title}
            <T variant="h1" color={fixed.accent}>
              .
            </T>
          </T>
          <T variant="lead" color={fixed.white}>
            {text}
          </T>
          {note ? (
            <T style={{ fontFamily: fonts.bodyItalic, fontSize: 15, lineHeight: 22 }} color="#C4C4C4">
              {note}
            </T>
          ) : null}
          {extra}
          <Button label={t.common.gotIt} onPress={dismiss} style={{ marginTop: 8, alignSelf: 'stretch' }} />
        </ScrollView>
      </View>
    </Modal>
  );
}
