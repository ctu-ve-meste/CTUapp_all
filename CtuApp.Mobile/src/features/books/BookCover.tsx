import { useEffect, useRef, useState } from 'react';
import { View } from 'react-native';
import { Image } from 'expo-image';
import { coverUrl } from '@/api/endpoints';
import type { BookDto } from '@/api/types';
import { useTheme } from '@/theme/theme';
import { radius } from '@/theme/tokens';
import { t } from '@/i18n/cs';
import { CoverPlaceholder, type CoverState } from './CoverPlaceholder';

// První načtení obálky může na serveru trvat (hledá se v externích zdrojích) nebo skončit přechodnou chybou.
// Appka proto po chybě zkusí obálku ještě dvakrát (po 2 s a po 4 s), než ji označí za nedostupnou.
const MAX_RETRIES = 2;
const RETRY_DELAY_MS = 2000;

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
  const [attempt, setAttempt] = useState(0);
  const retryTimer = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);
  useEffect(() => () => clearTimeout(retryTimer.current), []);
  const onError = () => {
    if (attempt < MAX_RETRIES) {
      retryTimer.current = setTimeout(() => setAttempt((a) => a + 1), RETRY_DELAY_MS * (attempt + 1));
    } else {
      setState('failed');
    }
  };
  return (
    <View
      accessible
      accessibilityRole="image"
      accessibilityLabel={t.common.coverOf(book.title)}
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
          key={attempt}
          source={{ uri: url }}
          style={{ position: 'absolute', top: 0, left: 0, width, height }}
          contentFit="cover"
          cachePolicy="disk"
          transition={150}
          onLoad={() => setState('loaded')}
          onError={onError}
          accessibilityIgnoresInvertColors
        />
      ) : null}
    </View>
  );
}
