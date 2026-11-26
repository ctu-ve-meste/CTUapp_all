import { View } from 'react-native';
import { Button } from '@/components/Button';
import { SectionHeading } from '@/components/Layout';
import { Screen } from '@/components/Screen';
import { useAppStore } from '@/state/app';
import { space } from '@/theme/tokens';
import { t } from '@/i18n/cs';

export default function Consent() {
  const agree = useAppStore((s) => s.agree);
  return (
    <Screen>
      <View style={{ padding: space.gutter, gap: space.s4 }}>
        <SectionHeading kicker={t.consent.kicker} title={t.consent.title} />
        <Button label={t.consent.agree} onPress={agree} />
      </View>
    </Screen>
  );
}
