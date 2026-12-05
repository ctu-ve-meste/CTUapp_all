import { useEffect, useState } from 'react';
import { View, type StyleProp, type ViewStyle } from 'react-native';
import Animated, {
  cancelAnimation,
  Easing,
  useAnimatedStyle,
  useReducedMotion,
  useSharedValue,
  withRepeat,
  withTiming,
  type SharedValue,
} from 'react-native-reanimated';
import { useTheme } from '@/theme/theme';
import { fonts } from '@/theme/tokens';
import { t } from '@/i18n/cs';
import { T } from './Text';

const GLYPHS = ['/', '|', '|', '/', '|', '/'];
const CYCLE_MS = 1200;
const PHASE_STEP = 0.12;
const WAVE_WIDTH = 0.4;
const SLOW_AFTER_MS = 5000;

function Glyph({ ch, index, progress, size, color }: { ch: string; index: number; progress: SharedValue<number>; size: number; color: string }) {
  const style = useAnimatedStyle(() => {
    let local = (progress.value - index * PHASE_STEP) % 1;
    if (local < 0) local += 1;
    const amt = local < WAVE_WIDTH ? Math.sin((Math.PI * local) / WAVE_WIDTH) : 0;
    return { opacity: 0.35 + 0.65 * amt, transform: [{ translateY: -size * 0.22 * amt }] };
  });
  return (
    <Animated.Text style={[{ fontFamily: fonts.head, fontSize: size, lineHeight: size * 1.3, color }, style]}>{ch}</Animated.Text>
  );
}

/**
 * Značkový indikátor načítání (BUGS 15): hřbety „/ | | / | /“, které postupně vlní.
 * Při vypnutých animacích v systému zůstane statický. Po 5 s ukáže „Server odpovídá pomalu…“.
 */
export function SpinesLoader({
  size = 18,
  slowText = true,
  style,
}: {
  size?: number;
  slowText?: boolean;
  style?: StyleProp<ViewStyle>;
}) {
  const { c } = useTheme();
  const reduced = useReducedMotion();
  const progress = useSharedValue(reduced ? 0.5 : 0);
  const [slow, setSlow] = useState(false);

  useEffect(() => {
    if (reduced) return;
    progress.value = withRepeat(withTiming(1, { duration: CYCLE_MS, easing: Easing.linear }), -1, false);
    return () => cancelAnimation(progress);
  }, [reduced, progress]);

  useEffect(() => {
    if (!slowText) return;
    const id = setTimeout(() => setSlow(true), SLOW_AFTER_MS);
    return () => clearTimeout(id);
  }, [slowText]);

  return (
    <View
      // alignSelf: 'stretch' – v rodiči s alignItems: 'center' (Seznamka) se loader jinak smrštil na šířku
      // obsahu a text „Server odpovídá pomalu…“ se na Androidu vykreslil posunutý doprava a mimo obrazovku.
      style={[{ alignSelf: 'stretch', alignItems: 'center', gap: 6 }, style]}
      accessible
      accessibilityRole="progressbar"
      accessibilityLabel={t.common.loading}
    >
      <View style={{ flexDirection: 'row', gap: 1, height: size * 1.6, alignItems: 'flex-end' }}>
        {GLYPHS.map((g, i) =>
          reduced ? (
            <T key={i} style={{ fontFamily: fonts.head, fontSize: size, lineHeight: size * 1.3, color: c.ink }}>
              {g}
            </T>
          ) : (
            <Glyph key={i} ch={g} index={i} progress={progress} size={size} color={c.ink} />
          ),
        )}
      </View>
      {slow ? (
        <T variant="meta" center style={{ alignSelf: 'stretch', paddingHorizontal: 16 }}>
          {t.common.slowServer}
        </T>
      ) : null}
    </View>
  );
}
