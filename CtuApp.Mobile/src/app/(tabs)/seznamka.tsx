import { ScrollView } from 'react-native';
import { AppHeader, SectionHeading } from '@/components/Layout';
import { Screen } from '@/components/Screen';
import { space } from '@/theme/tokens';
import { t } from '@/i18n/cs';

export default function Placeholder() {
  return (
    <Screen>
      <AppHeader />
      <ScrollView contentContainerStyle={{ paddingHorizontal: space.gutter }}>
        <SectionHeading kicker={t.seznamka.kicker} title={t.seznamka.title} />
      </ScrollView>
    </Screen>
  );
}
