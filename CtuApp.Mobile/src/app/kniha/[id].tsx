import { ScrollView, Share, View } from 'react-native';
import { useLocalSearchParams } from 'expo-router';
import { authorsText } from '@/api/endpoints';
import type { ReadingStatus } from '@/api/types';
import { Button } from '@/components/Button';
import { AppHeader, Card, Divider, EmptyState } from '@/components/Layout';
import { Screen } from '@/components/Screen';
import { SpinesLoader } from '@/components/SpinesLoader';
import { T } from '@/components/Text';
import { BookCover } from '@/features/books/BookCover';
import { StatusChips } from '@/features/books/StatusPicker';
import { useBook, useShelfMutation, useShelfStatus } from '@/features/books/hooks';
import { confirm, showMessage, toast } from '@/lib/dialog';
import { htmlToText } from '@/lib/html';
import { radius, space } from '@/theme/tokens';
import { t } from '@/i18n/cs';

/**
 * Detail knihy. Data okamžitě z cache (polička / hledání / seznamka), jinak GET /books/{id}.
 * Stav a odebrání fungují stejně jako v Poličce (F3).
 */
export default function BookDetail() {
  const params = useLocalSearchParams<{ id: string }>();
  const id = Number(params.id);
  const { data: book, isPending, isError, refetch } = useBook(id);
  const status = useShelfStatus(id);
  const mutate = useShelfMutation();

  const onStatus = (s: ReadingStatus) => {
    if (!book || s === status) return;
    mutate.mutate(status === null ? { kind: 'add', book, status: s } : { kind: 'status', book, status: s }, {
      onSuccess: () => toast(t.kniha.saved),
      onError: () => showMessage(t.common.error, t.kniha.saveError),
    });
  };

  const onRemove = async () => {
    if (!book) return;
    const ok = await confirm({ title: t.policka.removeTitle, message: t.policka.removeText, confirmLabel: t.policka.removeConfirm, destructive: true });
    if (ok) mutate.mutate({ kind: 'remove', book }, { onError: () => showMessage(t.common.error, t.kniha.saveError) });
  };

  if (!book) {
    return (
      <Screen>
        <AppHeader back />
        {isPending ? (
          <SpinesLoader style={{ marginTop: 48 }} />
        ) : isError ? (
          <EmptyState title={t.kniha.notFound} text={t.errors.network} actionLabel={t.common.retry} onAction={() => refetch()} />
        ) : null}
      </Screen>
    );
  }

  const description = htmlToText(book.description);

  return (
    <Screen>
      <AppHeader back />
      <ScrollView contentContainerStyle={{ paddingHorizontal: space.gutter, paddingBottom: 40 }}>
        <View style={{ alignItems: 'center', marginTop: 8, marginBottom: 20 }}>
          <BookCover book={book} width={180} height={270} rounded={radius.card} showUnavailable />
        </View>
        <T variant="h2" center accessibilityRole="header">
          {book.title}
        </T>
        <T variant="bodyMuted" center style={{ marginTop: 4, marginBottom: 24 }}>
          {authorsText(book, t.common.unknownAuthor)}
        </T>

        <T variant="kicker" center style={{ marginBottom: 8 }}>
          {t.kniha.shelfState}
        </T>
        <View style={{ alignItems: 'center', gap: 12, marginBottom: 24 }}>
          <StatusChips value={status} onChange={onStatus} />
          {status === null ? (
            <T variant="meta" center>
              {t.kniha.notOnShelf}
            </T>
          ) : (
            <Button variant="ghost" small icon="trash" label={t.policka.remove} onPress={onRemove} />
          )}
        </View>

        <View style={{ alignItems: 'center', marginBottom: 24 }}>
          <Button
            variant="ghost"
            small
            icon="external"
            label={t.common.share}
            onPress={() => Share.share({ message: `${book.title} – ${authorsText(book, t.common.unknownAuthor)}` }).catch(() => {})}
          />
        </View>

        <Divider />
        <T variant="h3" style={{ marginTop: 24, marginBottom: 12 }} accessibilityRole="header">
          {t.kniha.about}
        </T>
        <T variant={description ? 'body' : 'bodyMuted'} style={{ marginBottom: 24 }}>
          {description || t.kniha.noDescription}
        </T>

        {book.publisher || book.ean ? (
          <Card style={{ gap: 4 }}>
            {book.publisher ? <T variant="smallMuted">{`${t.kniha.publisher}: ${book.publisher}`}</T> : null}
            {book.ean ? <T variant="smallMuted" selectable>{`${t.kniha.isbn}: ${book.ean}`}</T> : null}
          </Card>
        ) : null}
      </ScrollView>
    </Screen>
  );
}
