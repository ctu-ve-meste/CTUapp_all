import { useState } from 'react';
import { View } from 'react-native';
import { Image } from 'expo-image';
import { coverUrl } from '@/api/endpoints';
import type { BookDto } from '@/api/types';
import { Spines } from '@/components/Layout';
import { useTheme } from '@/theme/theme';
import { radius } from '@/theme/tokens';

/** Obálka knihy z backendu (/books/cover/{ean}); bez obálky dekorativní hřbety. Cache na disku (expo-image). */
export function BookCover({
  book,
  width,
  height,
  rounded = radius.sm,
}: {
  book: Pick<BookDto, 'ean' | 'title'>;
  width: number;
  height: number;
  rounded?: number;
}) {
  const { c } = useTheme();
  const url = coverUrl(book);
  const [failed, setFailed] = useState(false);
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
        alignItems: 'center',
        justifyContent: 'center',
      }}
    >
      <Spines text="/||/" size={Math.max(14, width / 3)} />
      {url && !failed ? (
        <Image
          source={{ uri: url }}
          style={{ position: 'absolute', top: 0, left: 0, width, height }}
          contentFit="cover"
          cachePolicy="disk"
          transition={150}
          onError={() => setFailed(true)}
          accessibilityIgnoresInvertColors
        />
      ) : null}
    </View>
  );
}
