import { ScrollView } from 'react-native';
import { AppHeader, SectionHeading } from '@/components/Layout';
import { Screen } from '@/components/Screen';
import { space } from '@/theme/tokens';
import { t } from '@/i18n/cs';

export default function Nastaveni() {
  return (
    <Screen>
      <AppHeader back hideSettings />
      <ScrollView contentContainerStyle={{ paddingHorizontal: space.gutter }}>
        <SectionHeading kicker={t.nastaveni.kicker} title={t.nastaveni.title} />
      </ScrollView>
    </Screen>
  );
}
