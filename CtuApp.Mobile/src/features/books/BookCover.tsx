import { useState } from 'react';
import { View } from 'react-native';
import { Image } from 'expo-image';
import { coverUrl } from '@/api/endpoints';
import type { BookDto } from '@/api/types';
import { useTheme } from '@/theme/theme';
import { radius } from '@/theme/tokens';
import { CoverPlaceholder, type CoverState } from './CoverPlaceholder';

/**
 * Obálka knihy z backendu (/books/cover/{ean}), cache na disku (expo-image).
 * Během načítání pulzuje štítek z hřbetů; `showUnavailable` (velké obálky) po chybě napíše
 * „Obálka není k dispozici“ – v malých náhledech zůstane jen štítek.
 */
export function BookCover({
  book,
  width,
  height,
  rounded = radius.sm,
  showUnavailable,
}: {
  book: Pick<BookDto, 'ean' | 'title'>;
  width: number;
  height: number;
  rounded?: number;
  showUnavailable?: boolean;
}) {
  const { c } = useTheme();
  const url = coverUrl(book);
  const [state, setState] = useState<CoverState>(url ? 'loading' : 'none');
  return (
    <View
      style={{
        width,
        height,
        borderRadius: rounded,
        borderWidth: 1,
        borderColor: c.line,
        backgroundColor: c.cardRaised,
        overflow: 'hidden',
      }}
    >
      <CoverPlaceholder state={state} size={Math.max(14, width / 3)} color={c.decor} textColor={c.inkMuted} showUnavailable={showUnavailable} />
      {url && state !== 'failed' ? (
        <Image
          source={{ uri: url }}
          style={{ position: 'absolute', top: 0, left: 0, width, height }}
          contentFit="cover"
          cachePolicy="disk"
          transition={150}
          onLoad={() => setState('loaded')}
          onError={() => setState('failed')}
          accessibilityIgnoresInvertColors
        />
      ) : null}
    </View>
  );
}
