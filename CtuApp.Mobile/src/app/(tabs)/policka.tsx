import { useEffect, useMemo, useState } from 'react';
import { RefreshControl, ScrollView, TextInput, View } from 'react-native';
import { pushOnce } from '@/lib/navigation';
import { useQueryClient } from '@tanstack/react-query';
import { endpoints } from '@/api/endpoints';
import { ApiError, isServerUnavailable } from '@/api/client';
import { ReadingStatus, type BookDto } from '@/api/types';
import { Button, Chip, IconButton } from '@/components/Button';
import { Icon } from '@/components/Icon';
import { AppHeader, EmptyState, Notice, SectionHeading, Spines } from '@/components/Layout';
import { Screen } from '@/components/Screen';
import { Sheet } from '@/components/Sheet';
import { SpinesLoader } from '@/components/SpinesLoader';
import { T, Heading } from '@/components/Text';
import { TutorialOverlay } from '@/components/TutorialOverlay';
import { BookRow } from '@/features/books/BookRow';
import { StatusPill } from '@/features/books/StatusPicker';
import { primeBook, useBookSearch, useShelf, useShelfMutation } from '@/features/books/hooks';
import { shelfNote, sortShelf, type ShelfSort } from '@/features/books/shelfSort';
import { coverlessLast, matchesBook, validateQuery } from '@/features/books/search';
import { confirm, showMessage, toast } from '@/lib/dialog';
import { useTheme } from '@/theme/theme';
import { fonts, space } from '@/theme/tokens';
import { t } from '@/i18n/cs';

type Filter = -1 | ReadingStatus;
const FILTERS: Filter[] = [-1, ReadingStatus.ChciCist, ReadingStatus.PraveCtu, ReadingStatus.Precteno];

const SORTS: [ShelfSort, string][] = [
  ['added', t.policka.sortAdded],
  ['finished', t.policka.sortFinished],
  ['title', t.policka.sortTitle],
];

function useDebounced<T>(value: T, ms: number): T {
  const [v, setV] = useState(value);
  useEffect(() => {
    const id = setTimeout(() => setV(value), ms);
    return () => clearTimeout(id);
  }, [value, ms]);
  return v;
}

export default function Policka() {
  const { c } = useTheme();
  const qc = useQueryClient();
  const shelf = useShelf();
  const mutate = useShelfMutation();
  const [filter, setFilter] = useState<Filter>(-1);
  const [sort, setSort] = useState<ShelfSort>('added');
  const [optionsOpen, setOptionsOpen] = useState(false);
  const [query, setQuery] = useState('');
  const [reporting, setReporting] = useState(false);

  const trimmed = query.trim();
  const validity = validateQuery(trimmed);
  const debounced = useDebounced(validity === 'ok' ? trimmed : '', 500);
  const search = useBookSearch(debounced);
  const searching = trimmed.length > 2 && validity === 'ok' && (debounced !== trimmed || search.isFetching);

  const books = useMemo(() => shelf.data ?? [], [shelf.data]);
  const shelfIds = useMemo(() => new Set(books.map((b) => b.id)), [books]);
  const visible = useMemo(
    () => sortShelf(books.filter((b) => (filter === -1 || b.statusIndex === filter) && matchesBook(b, trimmed)), sort),
    [books, filter, trimmed, sort],
  );
  const dbResults = useMemo(() => coverlessLast((search.data ?? []).filter((b) => !shelfIds.has(b.id))), [search.data, shelfIds]);
  const showDb = trimmed.length > 2 && validity === 'ok' && debounced === trimmed && search.isSuccess;

  const openBook = (b: BookDto) => {
    primeBook(qc, b);
    pushOnce({ pathname: '/kniha/[id]', params: { id: String(b.id) } });
  };

  const onRemove = async (b: BookDto) => {
    const ok = await confirm({ title: t.policka.removeTitle, message: t.policka.removeText, confirmLabel: t.policka.removeConfirm, destructive: true });
    if (ok) mutate.mutate({ kind: 'remove', book: b }, { onError: () => showMessage(t.common.error, t.kniha.saveError) });
  };

  const onReport = async () => {
    setReporting(true);
    try {
      await endpoints.reportBook(trimmed.slice(0, 150));
      showMessage(t.policka.reportedTitle, t.policka.reported(trimmed), 'check');
    } catch {
      showMessage(t.common.error, t.errors.network);
    } finally {
      setReporting(false);
    }
  };

  const searchErrorText =
    search.error instanceof ApiError && search.error.kind === 'timeout'
      ? t.errors.timeout
      : isServerUnavailable(search.error)
        ? t.errors.network
        : t.errors.server;

  return (
    <Screen>
      <AppHeader />
      <ScrollView
        keyboardShouldPersistTaps="handled"
        contentContainerStyle={{ paddingHorizontal: space.gutter, paddingBottom: 32, gap: 16 }}
        refreshControl={<RefreshControl refreshing={shelf.isRefetching} onRefresh={() => void shelf.refetch()} tintColor={c.ink} />}
      >
        <SectionHeading kicker={t.policka.kicker} title={t.policka.title} />

        {/* Hledání */}
        <View
          style={{
            height: 52,
            borderRadius: 24,
            borderWidth: 2,
            borderColor: c.ink,
            backgroundColor: c.bg,
            paddingHorizontal: 16,
            flexDirection: 'row',
            alignItems: 'center',
            gap: 10,
          }}
        >
          <Icon name="search" color={c.inkMuted} size={20} />
          <TextInput
            value={query}
            onChangeText={setQuery}
            placeholder={t.policka.searchPlaceholder}
            placeholderTextColor={c.inkMuted}
            maxLength={120}
            returnKeyType="search"
            autoCorrect={false}
            style={{ flex: 1, fontFamily: fonts.body, fontSize: 16, color: c.ink, paddingVertical: 0 }}
            accessibilityLabel={t.policka.searchPlaceholder}
          />
          {query ? <IconButton icon="close" label={t.common.close} size={36} iconSize={18} onPress={() => setQuery('')} /> : null}
        </View>
        {validity === 'tooLong' ? <Notice icon="close" text={t.policka.queryTooLong} /> : null}
        {validity === 'invalid' ? <Notice icon="close" text={t.policka.queryInvalid} /> : null}

        {/* Uložené knihy */}
        <View style={{ flexDirection: 'row', alignItems: 'center', gap: 8 }}>
          <T variant="kicker">{t.policka.saved}</T>
          {shelf.isFetching && shelf.data ? <SpinesLoader size={12} slowText={false} style={{ alignSelf: 'auto' }} /> : null}
        </View>
        {/* Filtr a řazení: jedno malé tlačítko, volby jsou v panelu */}
        <View style={{ flexDirection: 'row' }}>
          <Button
            variant="ghost"
            small
            icon="chevronD"
            label={`${t.policka.filterLabel}: ${filter === -1 ? t.policka.filterAll : t.status[filter]} · ${t.policka.sortLabel}: ${SORTS.find(([m]) => m === sort)?.[1] ?? ''}`}
            onPress={() => setOptionsOpen(true)}
            style={{ flex: 1 }}
          />
        </View>
        <Sheet visible={optionsOpen} onClose={() => setOptionsOpen(false)}>
          <T variant="kicker">{t.policka.filterLabel}</T>
          <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: 6 }}>
            {FILTERS.map((f) => (
              <Chip
                key={f}
                label={f === -1 ? t.policka.filterAll : t.status[f]}
                selected={filter === f}
                onPress={() => {
                  setFilter(f);
                  // V „Přečteno“ dává smysl řadit podle dočtení, jinde podle přidání.
                  setSort(f === ReadingStatus.Precteno ? 'finished' : 'added');
                }}
              />
            ))}
          </View>
          <T variant="kicker" style={{ marginTop: 8 }}>{t.policka.sortLabel}</T>
          <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: 6 }}>
            {SORTS.map(([mode, label]) => (
              <Chip key={mode} label={label} selected={sort === mode} onPress={() => setSort(mode)} />
            ))}
          </View>
          <Button label={t.policka.optionsDone} onPress={() => setOptionsOpen(false)} style={{ marginTop: 12 }} />
        </Sheet>

        {shelf.isError && !shelf.data ? (
          <EmptyState title={t.errors.serverDownTitle} text={t.errors.network} actionLabel={t.common.retry} onAction={() => shelf.refetch()} />
        ) : shelf.isPending ? (
          <SpinesLoader style={{ marginVertical: 24 }} />
        ) : visible.length === 0 && !trimmed ? (
          books.length === 0 ? (
            <EmptyState title={t.policka.emptyTitle} text={t.policka.emptyText} />
          ) : (
            <EmptyState title={t.policka.emptyFilteredTitle} text={t.policka.emptyFilteredText} />
          )
        ) : (
          <View style={{ gap: 10 }}>
            {shelf.isError ? <Notice strong icon="refresh" text={t.errors.offlineCached} onPress={() => shelf.refetch()} /> : null}
            {visible.map((b) => (
              <BookRow key={b.id} book={b} note={shelfNote(b)} onPress={() => openBook(b)}>
                <StatusPill
                  value={b.statusIndex as ReadingStatus}
                  onChange={(s) =>
                    mutate.mutate({ kind: 'status', book: b, status: s }, { onError: () => showMessage(t.common.error, t.kniha.saveError) })
                  }
                />
                <View style={{ flex: 1 }} />
                <IconButton icon="trash" label={t.policka.remove} size={40} iconSize={20} color={c.inkMuted} onPress={() => onRemove(b)} />
              </BookRow>
            ))}
          </View>
        )}

        {/* Výsledky z databáze */}
        {trimmed.length > 2 && validity === 'ok' ? (
          <View style={{ gap: 10, marginTop: 8 }}>
            <View style={{ flexDirection: 'row', alignItems: 'center', gap: 8 }}>
              <T variant="kicker">{t.policka.fromDb}</T>
              {searching ? <SpinesLoader size={12} slowText={false} style={{ alignSelf: 'auto' }} /> : null}
            </View>
            {search.isError && !searching ? (
              <Notice text={searchErrorText} onPress={() => search.refetch()} />
            ) : showDb && dbResults.length > 0 ? (
              dbResults.map((b) => (
                <BookRow key={b.id} book={b} onPress={() => openBook(b)}>
                  <Button
                    small
                    icon="plus"
                    label={t.policka.add}
                    onPress={() =>
                      mutate.mutate(
                        { kind: 'add', book: b },
                        { onSuccess: () => toast(t.policka.added), onError: () => showMessage(t.common.error, t.kniha.saveError) },
                      )
                    }
                  />
                </BookRow>
              ))
            ) : showDb && (search.data?.length ?? 0) > 0 ? (
              <T variant="bodyMuted">{t.policka.alreadyOnShelf}</T>
            ) : null}

            {showDb && (search.data?.length ?? 0) === 0 ? (
              <View style={{ alignItems: 'center', gap: 10, paddingVertical: 16 }}>
                <Spines text="/|||/||//|||/||/" size={28} />
                <Heading variant="h3" center>
                  {t.policka.notFoundTitle}
                </Heading>
                <T variant="bodyMuted" center>
                  {t.policka.notFoundText}
                </T>
                <Button variant="ghost" small label={t.policka.report} loading={reporting} onPress={onReport} />
              </View>
            ) : null}
          </View>
        ) : null}
      </ScrollView>

      <TutorialOverlay
        id="policka"
        icon="search"
        kicker={t.policka.tutorial.kicker}
        title={t.policka.tutorial.title}
        text={t.policka.tutorial.text}
      />
    </Screen>
  );
}
