import { ScrollView, View } from 'react-native';
import { Image } from 'expo-image';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { Button } from '@/components/Button';
import { Card, Divider, ListRow, SectionHeading } from '@/components/Layout';
import { T } from '@/components/Text';
import { ensureToken } from '@/api/client';
import { config } from '@/config';
import { openUrl } from '@/lib/links';
import { useAppStore } from '@/state/app';
import { useTheme } from '@/theme/theme';
import { space } from '@/theme/tokens';
import { t } from '@/i18n/cs';

const logoBlack = require('../../assets/images/logo_full_black.svg');
const logoWhite = require('../../assets/images/logo_full_white.svg');

/** Souhlas při prvním spuštění. Bez souhlasu se nic neposílá na server (ani Sentry/push). */
export default function Consent() {
  const agree = useAppStore((s) => s.agree);
  const { c, scheme } = useTheme();
  const insets = useSafeAreaInsets();

  const onAgree = () => {
    agree();
    // Registrace zařízení na pozadí – UI na ní nečeká, API klient si ji případně zopakuje.
    ensureToken().catch(() => {});
  };

  return (
    <View style={{ flex: 1, backgroundColor: c.bg }}>
      <ScrollView contentContainerStyle={{ paddingHorizontal: space.gutter, paddingTop: 56 + insets.top, paddingBottom: 24 }}>
        <Image
          source={scheme === 'dark' ? logoWhite : logoBlack}
          style={{ height: 132, width: '100%', marginTop: 8, marginBottom: 28 }}
          contentFit="contain"
          contentPosition="left"
          accessibilityLabel={t.consent.logoLabel}
        />
        <SectionHeading kicker={t.consent.kicker} title={t.consent.title} size={32} />
        <T variant="lead" color={c.inkMuted} style={{ marginTop: 16, marginBottom: 28 }}>
          {t.consent.lead}
        </T>
        <Card flush>
          <ListRow icon="shield" title={t.consent.privacy} trailingIcon="external" onPress={() => openUrl(config.privacyUrl)} />
          <Divider inset={54} />
          <ListRow icon="document" title={t.consent.tos} trailingIcon="external" onPress={() => openUrl(config.tosUrl)} />
        </Card>
      </ScrollView>
      <View style={{ borderTopWidth: 1, borderTopColor: c.line, padding: space.gutter, paddingBottom: 20 + insets.bottom, gap: 12 }}>
        <T variant="meta" center>
          {t.consent.note}
        </T>
        <Button label={t.consent.agree} onPress={onAgree} />
      </View>
    </View>
  );
}
