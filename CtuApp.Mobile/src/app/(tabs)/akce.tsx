import { FlatList, RefreshControl, View } from 'react-native';
import { pushOnce } from '@/lib/navigation';
import { Chip } from '@/components/Button';
import { AppHeader, Divider, EmptyState, Notice } from '@/components/Layout';
import { Screen } from '@/components/Screen';
import { SpinesLoader } from '@/components/SpinesLoader';
import { Heading, T } from '@/components/Text';
import { TutorialOverlay } from '@/components/TutorialOverlay';
import { AkceMap } from '@/features/akce/AkceMap';
import { AkceListItem, FilterRow } from '@/features/akce/components';
import { useAkceData } from '@/features/akce/hooks';
import { useAppStore } from '@/state/app';
import { useTheme } from '@/theme/theme';
import { space } from '@/theme/tokens';
import { t } from '@/i18n/cs';

export default function Akce() {
  const { c } = useTheme();
  const mode = useAppStore((s) => s.akceMode);
  const setMode = useAppStore((s) => s.setAkceMode);
  const { akce, chips, active, visible, toggle, quick, toggleQuick } = useAkceData();

  const openDetail = (id: number) => pushOnce({ pathname: '/akce/[id]', params: { id: String(id) } });
  const failedWithoutData = akce.isError && !akce.data;

  return (
    <Screen>
      <AppHeader />
      <View style={{ paddingHorizontal: space.gutter, flexDirection: 'row', alignItems: 'center', gap: 8, paddingBottom: 12 }}>
        <Heading style={{ flex: 1 }}>{t.akce.title}</Heading>
        <Chip label={t.akce.map} selected={mode === 'map'} onPress={() => setMode('map')} />
        <Chip label={t.akce.list} selected={mode === 'list'} onPress={() => setMode('list')} />
      </View>
      <FilterRow chips={chips} active={active} onToggle={toggle} quick={quick} onQuick={toggleQuick} />
      <View style={{ marginTop: 12 }}>
        <Divider />
      </View>

      {failedWithoutData ? (
        <View style={{ flex: 1, justifyContent: 'center', paddingHorizontal: space.gutter }}>
          <EmptyState title={t.akce.loadErrorTitle} text={t.errors.network} actionLabel={t.common.retry} onAction={() => akce.refetch()} />
        </View>
      ) : akce.isPending ? (
        <SpinesLoader style={{ marginTop: 48 }} />
      ) : mode === 'map' ? (
        <AkceMap akce={visible} />
      ) : (
        <FlatList
          data={visible}
          keyExtractor={(a) => String(a.id)}
          contentContainerStyle={{ padding: space.gutter, gap: 10, paddingBottom: 32 }}
          refreshControl={<RefreshControl refreshing={akce.isRefetching} onRefresh={() => void akce.refetch()} tintColor={c.ink} />}
          ListHeaderComponent={
            <View style={{ gap: 8 }}>
              {akce.isError ? <Notice strong icon="refresh" text={t.errors.offlineCached} onPress={() => akce.refetch()} /> : null}
              <T variant="meta">{t.akce.count(visible.length)}</T>
            </View>
          }
          renderItem={({ item }) => <AkceListItem akce={item} onPress={() => openDetail(item.id)} />}
        />
      )}
      {/* Prázdný stav mimo seznam (B4) */}
      {!failedWithoutData && !akce.isPending && mode === 'list' && visible.length === 0 ? (
        <View style={{ position: 'absolute', left: space.gutter, right: space.gutter, top: 260 }} pointerEvents="box-none">
          <EmptyState title={t.akce.emptyTitle} text={quick === 'today' ? t.akce.emptyTodayText : t.akce.emptyText} />
        </View>
      ) : null}

      <TutorialOverlay id="akce" icon="pin" kicker={t.akce.tutorial.kicker} title={t.akce.tutorial.title} text={t.akce.tutorial.text} />
    </Screen>
  );
}
