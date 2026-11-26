import { ScrollView } from 'react-native';
import { AppHeader } from '@/components/Layout';
import { Heading } from '@/components/Text';
import { Screen } from '@/components/Screen';
import { space } from '@/theme/tokens';
import { t } from '@/i18n/cs';

export default function Placeholder() {
  return (
    <Screen>
      <AppHeader />
      <ScrollView contentContainerStyle={{ paddingHorizontal: space.gutter }}>
        <Heading>{t.akce.title}</Heading>
      </ScrollView>
    </Screen>
  );
}
