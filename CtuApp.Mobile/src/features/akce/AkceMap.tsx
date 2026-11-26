import { View } from 'react-native';
import type { AkceDto } from '@/api/types';
import { EmptyState } from '@/components/Layout';

/** Dočasná náhrada mapy (MapLibre + Mapy.com přijde v dalším kroku). */
export function AkceMap(_props: { akce: AkceDto[]; onSelect: (a: AkceDto) => void }) {
  return (
    <View style={{ flex: 1, justifyContent: 'center' }}>
      <EmptyState title="Mapa" text="Připravujeme." />
    </View>
  );
}
