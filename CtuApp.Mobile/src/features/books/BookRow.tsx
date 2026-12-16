import type { ReactNode } from 'react';
import { Pressable, View } from 'react-native';
import { authorsText } from '@/api/endpoints';
import type { BookDto } from '@/api/types';
import { T } from '@/components/Text';
import { useTheme } from '@/theme/theme';
import { radius } from '@/theme/tokens';
import { t } from '@/i18n/cs';
import { BookCover } from './BookCover';

/**
 * Karta knihy: obálka 56×84, název, autor; pod tím akce (stav, odebrat, přidat).
 * Klikací je obálka + text, akce jsou samostatné prvky (žádná vnořená tlačítka).
 */
export function BookRow({ book, onPress, note, children }: { book: BookDto; onPress: () => void; note?: string | null; children?: ReactNode }) {
  const { c } = useTheme();
  return (
    <View
      style={{
        borderRadius: radius.card,
        borderWidth: 1,
        borderColor: c.line,
        backgroundColor: c.card,
        overflow: 'hidden',
      }}
    >
      <Pressable
        onPress={onPress}
        accessibilityRole="button"
        accessibilityLabel={`${book.title}, ${authorsText(book, t.common.unknownAuthor)}`}
        style={({ pressed }) => ({
          flexDirection: 'row',
          gap: 14,
          padding: 12,
          paddingBottom: children ? 0 : 12,
          alignItems: 'center',
          backgroundColor: pressed ? c.cardRaised : 'transparent',
        })}
      >
        <BookCover book={book} width={56} height={84} />
        <View style={{ flex: 1, gap: 4 }}>
          <T variant="h4" numberOfLines={2}>
            {book.title}
          </T>
          <T variant="meta" numberOfLines={1}>
            {authorsText(book, t.common.unknownAuthor)}
          </T>
          {note ? (
            <T variant="meta" numberOfLines={1} style={{ opacity: 0.85 }}>
              {note}
            </T>
          ) : null}
        </View>
      </Pressable>
      {children ? (
        <View style={{ flexDirection: 'row', alignItems: 'center', gap: 8, paddingLeft: 82, paddingRight: 8, paddingVertical: 8 }}>
          {children}
        </View>
      ) : null}
    </View>
  );
}
