import { useEffect } from 'react';
import { Modal, Pressable, View } from 'react-native';
import Animated, { FadeInDown, FadeOutDown, useReducedMotion } from 'react-native-reanimated';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { useDialogStore } from '@/state/dialog';
import { useTheme } from '@/theme/theme';
import { fixed, fonts, radius, space } from '@/theme/tokens';
import { Button } from './Button';
import { Icon } from './Icon';
import { Heading, T } from './Text';

const TOAST_MS = 2200;

/** Vykresluje vlastní dialog (modal v brandu) a toast. Vložený jednou v kořenovém layoutu. */
export function DialogHost() {
  return (
    <>
      <DialogModal />
      <Toast />
    </>
  );
}

function DialogModal() {
  const { c } = useTheme();
  const reduced = useReducedMotion();
  const dialog = useDialogStore((s) => s.dialog);
  const close = useDialogStore((s) => s.close);
  return (
    <Modal visible={!!dialog} transparent animationType={reduced ? 'none' : 'fade'} statusBarTranslucent onRequestClose={() => {
        if (dialog) close(dialog.cancelValue);
      }}>
      <View style={{ flex: 1, justifyContent: 'center', padding: space.gutter }}>
        <Pressable
          style={{ position: 'absolute', inset: 0, backgroundColor: 'rgba(0,0,0,0.6)' }}
          onPress={() => {
            if (dialog) close(dialog.cancelValue);
          }}
          accessibilityLabel={dialog?.cancelValue === 'ok' ? 'OK' : 'Zavřít'}
        />
        {dialog ? (
          <View
            accessibilityViewIsModal
            style={{
              backgroundColor: c.card,
              borderRadius: radius.card,
              borderWidth: 1,
              borderColor: c.line,
              padding: 24,
              gap: 12,
              maxWidth: 440,
              width: '100%',
              alignSelf: 'center',
            }}
          >
            {dialog.icon ? (
              <View
                style={{
                  width: 48,
                  height: 48,
                  borderRadius: 24,
                  backgroundColor: fixed.accent,
                  alignItems: 'center',
                  justifyContent: 'center',
                  marginBottom: 4,
                }}
              >
                <Icon name={dialog.icon} color={fixed.onAccent} />
              </View>
            ) : null}
            <Heading variant="h3">{dialog.title}</Heading>
            {dialog.message ? <T variant="body" color={c.inkMuted}>{dialog.message}</T> : null}
            <View style={{ gap: 10, marginTop: 8 }}>
              {dialog.buttons.map((b) => (
                <Button key={b.value} label={b.label} variant={b.variant ?? 'primary'} onPress={() => close(b.value)} />
              ))}
            </View>
          </View>
        ) : null}
      </View>
    </Modal>
  );
}

function Toast() {
  const { c } = useTheme();
  const insets = useSafeAreaInsets();
  const reduced = useReducedMotion();
  const toast = useDialogStore((s) => s.toast);
  const hide = useDialogStore((s) => s.hideToast);

  useEffect(() => {
    if (!toast) return;
    const id = setTimeout(() => hide(toast.id), TOAST_MS);
    return () => clearTimeout(id);
  }, [toast, hide]);

  if (!toast) return null;
  return (
    <View pointerEvents="box-none" style={{ position: 'absolute', left: 0, right: 0, bottom: insets.bottom + 84, alignItems: 'center' }}>
      <Animated.View
        key={toast.id}
        entering={reduced ? undefined : FadeInDown.duration(180)}
        exiting={reduced ? undefined : FadeOutDown.duration(180)}
        accessibilityLiveRegion="polite"
        accessibilityRole="alert"
        style={{
          flexDirection: 'row',
          alignItems: 'center',
          gap: 8,
          maxWidth: '88%',
          paddingHorizontal: 16,
          paddingVertical: 10,
          borderRadius: 999,
          backgroundColor: c.ink,
        }}
      >
        <Pressable onPress={() => hide(toast.id)} style={{ flexDirection: 'row', alignItems: 'center', gap: 8 }}>
          <View style={{ width: 22, height: 22, borderRadius: 11, backgroundColor: fixed.accent, alignItems: 'center', justifyContent: 'center' }}>
            <Icon name={toast.icon} color={fixed.onAccent} size={14} strokeWidth={2.5} />
          </View>
          <T style={{ fontFamily: fonts.head, fontSize: 14, lineHeight: 18 }} color={c.bg} numberOfLines={3}>
            {toast.text}
          </T>
        </Pressable>
      </Animated.View>
    </View>
  );
}
