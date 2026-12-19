import { useEffect, useMemo, useRef, useState } from 'react';
import { Pressable, View } from 'react-native';
import { pushOnce } from '@/lib/navigation';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { ApiError } from '@/api/client';
import { endpoints } from '@/api/endpoints';
import { qk } from '@/api/queryClient';
import type { BookDto } from '@/api/types';
import { IconButton } from '@/components/Button';
import { Icon } from '@/components/Icon';
import { AppHeader, EmptyState, SectionHeading } from '@/components/Layout';
import { Screen } from '@/components/Screen';
import { SpinesLoader } from '@/components/SpinesLoader';
import { T } from '@/components/Text';
import { TutorialOverlay } from '@/components/TutorialOverlay';
import { primeBook, useShelfMutation } from '@/features/books/hooks';
import { SwipeCard, type SwipeCardHandle } from '@/features/seznamka/SwipeCard';
import { pickBatch, useSeznamkaStore } from '@/features/seznamka/store';
import { showMessage } from '@/lib/dialog';
import { useTheme } from '@/theme/theme';
import { fixed, fonts, space } from '@/theme/tokens';
import { t } from '@/i18n/cs';

const CARD_RATIO = 1.45;

export default function Seznamka() {
  const qc = useQueryClient();
  const addMutation = useShelfMutation();
  const { day, swipedIds, batchIds, ensureToday, setBatch, markSwiped } = useSeznamkaStore();
  const [area, setArea] = useState({ w: 0, h: 0 });
  const topRef = useRef<SwipeCardHandle>(null);

  // Dávka se drží celý den (persistovaná cache) – přepnutí tabu nic nenačítá.
  const dating = useQuery({
    queryKey: qk.dating,
    queryFn: endpoints.dating,
    staleTime: 12 * 60 * 60_000,
    retry: (n, e) => e instanceof ApiError && e.status === 503 && n < 2,
    retryDelay: (_n, e) => (e instanceof ApiError && e.retryAfterSec ? Math.min(e.retryAfterSec, 30) : 5) * 1000,
  });

  useEffect(() => {
    ensureToday();
  }, [ensureToday]);

  // Nová várka, když dnešní ještě není (nebo přišla nová data).
  useEffect(() => {
    if (!dating.data || day === null) return;
    if (batchIds.length === 0) {
      setBatch(pickBatch(dating.data.map((b) => b.id), swipedIds));
    }
  }, [dating.data, day, batchIds.length, swipedIds, setBatch]);

  const byId = useMemo(() => new Map((dating.data ?? []).map((b) => [b.id, b] as const)), [dating.data]);
  const deck = useMemo(
    () => batchIds.filter((id) => !swipedIds.includes(id)).map((id) => byId.get(id)).filter((b): b is BookDto => !!b),
    [batchIds, swipedIds, byId],
  );

  const onSwiped = (book: BookDto, dir: -1 | 1) => {
    markSwiped(book.id);
    if (dir === 1) {
      addMutation.mutate({ kind: 'add', book }, { onError: () => showMessage(t.common.error, t.seznamka.addError) });
    } else {
      // Odmítnutí se posílá na server kvůli doporučování; když selže, nic se neděje (jen se kniha může vrátit).
      endpoints.skipDatingBook(book.id).catch(() => {});
    }
  };

  const refresh = async () => {
    const res = await dating.refetch();
    if (!res.data) return;
    const next = pickBatch(res.data.map((b) => b.id), useSeznamkaStore.getState().swipedIds);
    if (next.length === 0) showMessage(t.seznamka.emptyTitle, t.seznamka.allSeen);
    setBatch(next);
  };

  const openBook = (b: BookDto) => {
    primeBook(qc, b);
    pushOnce({ pathname: '/kniha/[id]', params: { id: String(b.id) } });
  };

  const cardW = Math.min(area.w, (area.h || 1) / CARD_RATIO);
  const cardH = cardW * CARD_RATIO;
  const err = dating.error;
  const warming = err instanceof ApiError && err.status === 503;

  let content: React.ReactNode;
  if (deck.length > 0 && cardW > 0) {
    const visible = deck.slice(0, 2).reverse();
    content = visible.map((book) => {
      const isTop = book.id === deck[0].id;
      return (
        <SwipeCard
          key={book.id}
          ref={isTop ? topRef : undefined}
          book={book}
          width={cardW}
          height={cardH}
          active={isTop}
          onSwiped={(dir) => onSwiped(book, dir)}
          onOpen={() => openBook(book)}
        />
      );
    });
  } else if (dating.isPending || (dating.isFetching && deck.length === 0)) {
    content = <SpinesLoader size={24} />;
  } else if (err && !dating.data) {
    content = (
      <EmptyState
        title={t.errors.serverDownTitle}
        text={warming ? t.seznamka.warming : t.errors.network}
        actionLabel={t.common.retry}
        onAction={() => dating.refetch()}
      />
    );
  } else {
    content = <EmptyState title={t.seznamka.emptyTitle} text={t.seznamka.emptyText} actionLabel={t.seznamka.refresh} onAction={refresh} />;
  }

  return (
    <Screen>
      <AppHeader
        trailing={<IconButton icon="refresh" label={t.seznamka.refresh} onPress={refresh} />}
      />
      <View style={{ flex: 1, paddingHorizontal: space.gutter, paddingBottom: 16 }}>
        <SectionHeading kicker={t.seznamka.kicker} title={t.seznamka.title} />
        <View
          style={{ flex: 1, marginTop: 16, alignItems: 'center', justifyContent: 'center' }}
          onLayout={(e) => setArea({ w: e.nativeEvent.layout.width, h: e.nativeEvent.layout.height })}
        >
          {content}
        </View>
        {deck.length > 0 ? (
          <View style={{ flexDirection: 'row', justifyContent: 'center', gap: 32, marginTop: 16 }}>
            <RoundButton icon="close" label={t.seznamka.nope} onPress={() => topRef.current?.swipe(-1)} />
            <RoundButton icon="heart" label={t.seznamka.like} filled onPress={() => topRef.current?.swipe(1)} />
          </View>
        ) : null}
      </View>

      <TutorialOverlay
        id="seznamka"
        icon="heart"
        kicker={t.seznamka.tutorial.kicker}
        title={t.seznamka.tutorial.title}
        text={t.seznamka.tutorial.text}
        extra={
          <View style={{ flexDirection: 'row', gap: 12, flexWrap: 'wrap' }}>
            <View style={{ borderWidth: 2, borderColor: fixed.white, borderRadius: 999, paddingHorizontal: 16, paddingVertical: 8 }}>
              <T style={{ fontFamily: fonts.head, fontSize: 14, color: fixed.white }}>{t.seznamka.tutorial.left}</T>
            </View>
            <View style={{ backgroundColor: fixed.accent, borderRadius: 999, paddingHorizontal: 16, paddingVertical: 8 }}>
              <T style={{ fontFamily: fonts.head, fontSize: 14, color: fixed.onAccent }}>{t.seznamka.tutorial.right}</T>
            </View>
          </View>
        }
      />
    </Screen>
  );
}

function RoundButton({ icon, label, filled, onPress }: { icon: 'close' | 'heart'; label: string; filled?: boolean; onPress: () => void }) {
  const { c } = useTheme();
  return (
    <Pressable
      onPress={onPress}
      accessibilityRole="button"
      accessibilityLabel={label}
      style={({ pressed }) => ({
        width: 64,
        height: 64,
        borderRadius: 32,
        alignItems: 'center',
        justifyContent: 'center',
        backgroundColor: filled ? fixed.accent : 'transparent',
        borderWidth: filled ? c.accentEdgeWidth : 2,
        borderColor: filled ? c.accentEdge : c.ink,
        opacity: pressed ? 0.85 : 1,
      })}
    >
      <Icon name={icon} color={filled ? fixed.onAccent : c.ink} size={28} />
    </Pressable>
  );
}
