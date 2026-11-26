import { ActivityIndicator, ScrollView } from 'react-native';
import { useLocalSearchParams } from 'expo-router';
import { AppHeader, EmptyState } from '@/components/Layout';
import { Screen } from '@/components/Screen';
import { AkceDetailContent } from '@/features/akce/components';
import { useAkceById } from '@/features/akce/hooks';
import { useTheme } from '@/theme/theme';
import { space } from '@/theme/tokens';
import { t } from '@/i18n/cs';

/** Detail akce jako samostatná stránka (otevírá se ze seznamu, B7). */
export default function AkceDetail() {
  const { c } = useTheme();
  const { id } = useLocalSearchParams<{ id: string }>();
  const { akce, isPending, isError, refetch } = useAkceById(Number(id));
  return (
    <Screen>
      <AppHeader back />
      {akce ? (
        <ScrollView contentContainerStyle={{ paddingHorizontal: space.gutter, paddingBottom: 40 }}>
          <AkceDetailContent akce={akce} />
        </ScrollView>
      ) : isPending ? (
        <ActivityIndicator color={c.accentInk} style={{ marginTop: 48 }} />
      ) : (
        <EmptyState
          title={isError ? t.akce.loadErrorTitle : t.akce.emptyTitle}
          text={isError ? t.errors.network : undefined}
          actionLabel={isError ? t.common.retry : undefined}
          onAction={isError ? () => refetch() : undefined}
        />
      )}
    </Screen>
  );
}
