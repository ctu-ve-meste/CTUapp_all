import { useEffect } from 'react';
import { View } from 'react-native';
import Animated, { cancelAnimation, useAnimatedStyle, useReducedMotion, useSharedValue, withRepeat, withTiming } from 'react-native-reanimated';
import { T } from '@/components/Text';
import { fonts } from '@/theme/tokens';
import { t } from '@/i18n/cs';

export type CoverState = 'loading' | 'loaded' | 'failed' | 'none';

/**
 * Zástupný štítek „/||/“ pod obálkou (BUGS 15, 18): během načítání jemně pulzuje, po chybě
 * ve velkých obálkách ukáže „Obálka není k dispozici“. Po načtení obálky ho obrázek zakryje.
 */
export function CoverPlaceholder({
  state,
  size,
  color,
  textColor,
  showUnavailable,
  glyphs = '/||/',
}: {
  state: CoverState;
  size: number;
  color: string;
  textColor: string;
  showUnavailable?: boolean;
  glyphs?: string;
}) {
  const reduced = useReducedMotion();
  const opacity = useSharedValue(1);
  useEffect(() => {
    if (state === 'loading' && !reduced) {
      opacity.value = withRepeat(withTiming(0.35, { duration: 700 }), -1, true);
    } else {
      cancelAnimation(opacity);
      opacity.value = 1;
    }
    return () => cancelAnimation(opacity);
  }, [state, reduced, opacity]);
  const style = useAnimatedStyle(() => ({ opacity: opacity.value }));

  if (state === 'loaded') return null;
  return (
    <View
      style={{ position: 'absolute', top: 0, left: 0, right: 0, bottom: 0, alignItems: 'center', justifyContent: 'center', gap: 8 }}
      accessibilityElementsHidden={state !== 'failed'}
      importantForAccessibility={state === 'failed' ? 'auto' : 'no-hide-descendants'}
    >
      <Animated.Text numberOfLines={1} style={[{ fontFamily: fonts.head, fontSize: size, lineHeight: size * 1.25, color }, style]}>
        {glyphs}
      </Animated.Text>
      {showUnavailable && (state === 'failed' || state === 'none') ? (
        <T variant="meta" center color={textColor} style={{ paddingHorizontal: 12 }}>
          {t.common.coverUnavailable}
        </T>
      ) : null}
    </View>
  );
}
