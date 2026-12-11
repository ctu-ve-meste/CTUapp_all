import { forwardRef, useImperativeHandle, useRef, useState } from 'react';
import { Pressable, View, type AccessibilityActionEvent } from 'react-native';
import { Image } from 'expo-image';
import { GestureDetector, usePanGesture } from 'react-native-gesture-handler';
import Animated, { Extrapolation, interpolate, useAnimatedStyle, useReducedMotion, useSharedValue, withSpring, withTiming } from 'react-native-reanimated';
import { scheduleOnRN } from 'react-native-worklets';
import Svg, { Defs, LinearGradient, Rect, Stop } from 'react-native-svg';
import { authorsText, coverUrl } from '@/api/endpoints';
import type { BookDto } from '@/api/types';
import { T } from '@/components/Text';
import { htmlToText } from '@/lib/html';
import { fixed, fonts, spinesPattern } from '@/theme/tokens';
import { t } from '@/i18n/cs';
import { swipeDecision } from './store';
import { CoverPlaceholder, type CoverState } from '@/features/books/CoverPlaceholder';

export type SwipeCardHandle = { swipe: (dir: -1 | 1) => void };

const MAX_ROTATION = 20;
const STAMP_FULL_AT = 60;

/**
 * Karta knihy v Seznamce. Doprava = chci číst, doleva = zahodit.
 * Práh ~15 % šířky karty nebo rychlé švihnutí, bez korekce hustoty (BUGS B5).
 */
export const SwipeCard = forwardRef<
  SwipeCardHandle,
  { book: BookDto; width: number; height: number; active: boolean; onSwiped: (dir: -1 | 1) => void; onOpen: () => void }
>(function SwipeCard({ book, width, height, active, onSwiped, onOpen }, ref) {
  const reduced = useReducedMotion();
  const tx = useSharedValue(0);
  const ty = useSharedValue(0);
  // Po tažení se nesmí zároveň „kliknout“ na kartu (otevřít detail).
  const dragging = useRef(false);
  const setDragging = (v: boolean) => {
    if (v) dragging.current = true;
    else setTimeout(() => (dragging.current = false), 250);
  };

  const flyOut = (dir: -1 | 1) => {
    'worklet';
    tx.value = withTiming(dir * width * 1.6, { duration: reduced ? 0 : 220 }, (done) => {
      if (done) scheduleOnRN(onSwiped, dir);
    });
  };

  useImperativeHandle(ref, () => ({ swipe: (dir) => flyOut(dir) }));

  const pan = usePanGesture({
    enabled: active,
    activeOffsetX: [-12, 12],
    failOffsetY: [-40, 40],
    onActivate: () => {
      'worklet';
      scheduleOnRN(setDragging, true);
    },
    onFinalize: () => {
      'worklet';
      scheduleOnRN(setDragging, false);
    },
    onUpdate: (e) => {
      'worklet';
      tx.value = e.translationX;
      ty.value = Math.min(50, Math.max(-50, e.translationY * 0.3));
    },
    onDeactivate: (e) => {
      'worklet';
      const dir = swipeDecision(e.translationX, e.velocityX, width);
      if (dir !== 0) flyOut(dir);
      else {
        tx.value = reduced ? 0 : withSpring(0);
        ty.value = reduced ? 0 : withSpring(0);
      }
    },
  });

  const cardStyle = useAnimatedStyle(() => ({
    transform: [
      { translateX: tx.value },
      { translateY: ty.value },
      { rotate: `${reduced ? 0 : interpolate(tx.value, [-width, 0, width], [-MAX_ROTATION, 0, MAX_ROTATION], Extrapolation.CLAMP)}deg` },
    ],
  }));
  const likeStyle = useAnimatedStyle(() => ({
    opacity: interpolate(tx.value, [0, STAMP_FULL_AT], [0, 1], Extrapolation.CLAMP),
  }));
  const nopeStyle = useAnimatedStyle(() => ({
    opacity: interpolate(tx.value, [-STAMP_FULL_AT, 0], [1, 0], Extrapolation.CLAMP),
  }));

  const url = coverUrl(book);
  const [coverState, setCoverState] = useState<CoverState>(url ? 'loading' : 'none');
  const description = htmlToText(book.description);

  return (
    <GestureDetector gesture={pan}>
      <Animated.View
        style={[
          {
            position: 'absolute',
            width,
            height,
            borderRadius: 12,
            borderWidth: 1,
            borderColor: fixed.black,
            backgroundColor: '#111111',
            overflow: 'hidden',
          },
          cardStyle,
        ]}
      >
        <Pressable
          style={{ flex: 1 }}
          onPress={() => {
            if (!dragging.current) onOpen();
          }}
          disabled={!active}
          accessibilityRole="button"
          accessibilityLabel={`${book.title}, ${authorsText(book, t.common.unknownAuthor)}`}
          accessibilityHint={t.seznamka.cardHint}
          accessibilityActions={[
            { name: 'activate', label: t.seznamka.cardOpen },
            { name: 'like', label: t.seznamka.like },
            { name: 'nope', label: t.seznamka.nope },
          ]}
          onAccessibilityAction={(e: AccessibilityActionEvent) => {
            if (e.nativeEvent.actionName === 'like') flyOut(1);
            else if (e.nativeEvent.actionName === 'nope') flyOut(-1);
            else if (e.nativeEvent.actionName === 'activate') onOpen();
          }}
        >
          {/* Zástupný štítek v horní části (dolní část zakrývá text karty) */}
          <View style={{ position: 'absolute', top: 0, left: 0, right: 0, bottom: 200 }}>
            <CoverPlaceholder state={coverState} size={40} color="#2E2E2E" textColor="#9A9A9A" showUnavailable glyphs={spinesPattern} />
          </View>
          {url && coverState !== 'failed' ? (
            <Image
              source={{ uri: url }}
              style={{ position: 'absolute', inset: 0 }}
              contentFit="cover"
              cachePolicy="disk"
              transition={150}
              onLoad={() => setCoverState('loaded')}
              onError={() => setCoverState('failed')}
            />
          ) : null}
          <Svg style={{ position: 'absolute', left: 0, right: 0, bottom: 0 }} width={width} height={260}>
            <Defs>
              <LinearGradient id="g" x1="0" y1="0" x2="0" y2="1">
                <Stop offset="0" stopColor="#000" stopOpacity="0" />
                <Stop offset="0.35" stopColor="#000" stopOpacity="0.85" />
                <Stop offset="1" stopColor="#000" stopOpacity="1" />
              </LinearGradient>
            </Defs>
            <Rect x="0" y="0" width={width} height={260} fill="url(#g)" />
          </Svg>
          <View style={{ position: 'absolute', left: 0, right: 0, bottom: 0, padding: 20, gap: 4 }}>
            <T maxFontSizeMultiplier={1.3} style={{ fontFamily: fonts.head, fontSize: 26, lineHeight: 30, color: fixed.white }} numberOfLines={2}>
              {book.title}
            </T>
            <T maxFontSizeMultiplier={1.3} style={{ fontFamily: fonts.body, fontSize: 15, lineHeight: 21, color: '#C4C4C4' }} numberOfLines={1}>
              {authorsText(book, t.common.unknownAuthor)}
            </T>
            {description ? (
              <T maxFontSizeMultiplier={1.3} style={{ fontFamily: fonts.body, fontSize: 13, lineHeight: 19, color: '#C4C4C4', marginTop: 4 }} numberOfLines={3}>
                {description}
              </T>
            ) : null}
          </View>
        </Pressable>

        <Animated.View
          pointerEvents="none"
          style={[
            {
              position: 'absolute',
              top: 36,
              left: 20,
              transform: [{ rotate: '-15deg' }],
              backgroundColor: fixed.accent,
              borderWidth: 3,
              borderColor: fixed.black,
              borderRadius: 8,
              paddingHorizontal: 12,
              paddingVertical: 4,
            },
            likeStyle,
          ]}
        >
          <T maxFontSizeMultiplier={1} style={{ fontFamily: fonts.head, fontSize: 34, lineHeight: 40, color: fixed.black }}>{t.seznamka.stampLike}</T>
        </Animated.View>
        <Animated.View
          pointerEvents="none"
          style={[
            {
              position: 'absolute',
              top: 36,
              right: 20,
              transform: [{ rotate: '15deg' }],
              backgroundColor: 'rgba(0,0,0,0.45)',
              borderWidth: 4,
              borderColor: fixed.white,
              borderRadius: 8,
              paddingHorizontal: 12,
              paddingVertical: 4,
            },
            nopeStyle,
          ]}
        >
          <T maxFontSizeMultiplier={1} style={{ fontFamily: fonts.head, fontSize: 34, lineHeight: 40, color: fixed.white }}>{t.seznamka.stampNope}</T>
        </Animated.View>
      </Animated.View>
    </GestureDetector>
  );
});
