import type { ReactNode } from 'react';
import { Pressable, View, type StyleProp, type ViewStyle } from 'react-native';
import { Image } from 'expo-image';
import { router } from 'expo-router';
import { pushOnce } from '@/lib/navigation';
import { spinesPattern, spinesSuffix, space, radius, typography } from '@/theme/tokens';
import { useTheme } from '@/theme/theme';
import { t } from '@/i18n/cs';
import { T, Heading } from './Text';
import { Button, IconButton } from './Button';
import { Icon, type IconName } from './Icon';

const logoBlack = require('../../assets/images/logo_ctu_black.svg');
const logoWhite = require('../../assets/images/logo_ctu_white.svg');

/** Hlavička: logo (nebo Zpět) vlevo, volitelný prvek + Nastavení vpravo. */
export function AppHeader({ back, trailing, hideSettings }: { back?: boolean; trailing?: ReactNode; hideSettings?: boolean }) {
  const { scheme, c } = useTheme();
  return (
    <View style={{ height: 56, paddingLeft: 12, paddingRight: 8, flexDirection: 'row', alignItems: 'center', backgroundColor: c.bg }}>
      {back ? (
        <IconButton
          icon="back"
          label={t.common.back}
          onPress={() => (router.canGoBack() ? router.back() : router.replace('/'))}
        />
      ) : (
        <Image
          source={scheme === 'dark' ? logoWhite : logoBlack}
          style={{ height: 26, width: 80 }}
          contentFit="contain"
          contentPosition="left"
          accessibilityLabel="Čtu ve městě"
        />
      )}
      <View style={{ flex: 1 }} />
      {trailing}
      {hideSettings ? null : <IconButton icon="settings" label={t.common.settings} onPress={() => pushOnce('/nastaveni')} />}
    </View>
  );
}

/** Dekorativní knižní hřbety (skryté pro čtečky obrazovky). */
export function Spines({ text = spinesSuffix, size = 13, color }: { text?: string; size?: number; color?: string }) {
  const { c } = useTheme();
  return (
    <T
      accessibilityElementsHidden
      importantForAccessibility="no-hide-descendants"
      numberOfLines={1}
      style={{ fontFamily: typography.h1.fontFamily, fontSize: size, lineHeight: size * 1.3, color: color ?? c.decor }}
    >
      {text}
    </T>
  );
}

/** Kicker v akcentu + hřbety, pod tím H1 s tečkou. */
export function SectionHeading({ kicker, title, size = 30 }: { kicker: string; title: string; size?: number }) {
  const { c } = useTheme();
  return (
    <View style={{ gap: space.s2, paddingTop: space.s2 }}>
      <View style={{ flexDirection: 'row', alignItems: 'center' }}>
        <T variant="kickerAccent">{kicker}</T>
        <View style={{ marginLeft: 8 }}>
          <Spines text={spinesSuffix} color={c.ink} />
        </View>
      </View>
      <Heading style={{ fontSize: size, lineHeight: size * 1.2 }}>{title}</Heading>
    </View>
  );
}

export function Card({ children, flush, style }: { children: ReactNode; flush?: boolean; style?: StyleProp<ViewStyle> }) {
  const { c } = useTheme();
  return (
    <View
      style={[
        {
          backgroundColor: c.card,
          borderColor: c.line,
          borderWidth: 1,
          borderRadius: radius.card,
          padding: flush ? 0 : space.s3,
          overflow: 'hidden',
        },
        style,
      ]}
    >
      {children}
    </View>
  );
}

export function Divider({ inset = 0 }: { inset?: number }) {
  const { c } = useTheme();
  return <View style={{ height: 1, backgroundColor: c.line, marginLeft: inset }} />;
}

/** Řádek seznamu v kartě (Nastavení, souhlas): ikona, text, šipka. */
export function ListRow({
  icon,
  title,
  subtitle,
  onPress,
  trailingIcon = 'chevronR',
}: {
  icon: IconName;
  title: string;
  subtitle?: string;
  onPress?: () => void;
  trailingIcon?: IconName | null;
}) {
  const { c } = useTheme();
  return (
    <Pressable
      onPress={onPress}
      accessibilityRole={onPress ? 'link' : undefined}
      style={({ pressed }) => ({
        minHeight: 56,
        paddingHorizontal: space.s3,
        paddingVertical: 10,
        flexDirection: 'row',
        alignItems: 'center',
        gap: 14,
        backgroundColor: pressed ? c.cardRaised : 'transparent',
      })}
    >
      <Icon name={icon} color={c.ink} />
      <View style={{ flex: 1 }}>
        <T variant="h4">{title}</T>
        {subtitle ? <T variant="meta">{subtitle}</T> : null}
      </View>
      {trailingIcon ? <Icon name={trailingIcon} color={c.inkMuted} size={20} /> : null}
    </Pressable>
  );
}

/** Prázdný stav: hřbety, H3 s tečkou, text, volitelné tlačítko. Mimo seznam (BUGS B4). */
export function EmptyState({
  title,
  text,
  actionLabel,
  onAction,
}: {
  title: string;
  text?: string;
  actionLabel?: string;
  onAction?: () => void;
}) {
  return (
    <View style={{ alignItems: 'center', gap: 10, paddingVertical: 24, paddingHorizontal: 8 }}>
      <Spines text={`${spinesSuffix}${spinesSuffix}`} size={28} />
      <Heading variant="h3" center>
        {title}
      </Heading>
      {text ? (
        <T variant="bodyMuted" center>
          {text}
        </T>
      ) : null}
      {actionLabel && onAction ? <Button label={actionLabel} onPress={onAction} variant="ghost" small /> : null}
    </View>
  );
}

/** Notice pruh (offline / chyba synchronizace). */
export function Notice({ text, icon = 'refresh', onPress, strong }: { text: string; icon?: IconName; onPress?: () => void; strong?: boolean }) {
  const { c } = useTheme();
  return (
    <Pressable
      onPress={onPress}
      accessibilityRole={onPress ? 'button' : 'alert'}
      accessibilityLiveRegion={strong ? 'polite' : 'none'}
      style={{
        flexDirection: 'row',
        alignItems: 'center',
        gap: 10,
        padding: 12,
        minHeight: 48,
        borderRadius: radius.card,
        borderWidth: strong ? 2 : 1,
        borderColor: strong ? c.ink : c.line,
        backgroundColor: c.card,
      }}
    >
      <Icon name={icon} color={strong ? c.ink : c.inkMuted} size={18} />
      <T variant="small" style={{ flex: 1 }} color={strong ? c.ink : c.inkMuted}>
        {text}
      </T>
    </Pressable>
  );
}

export { spinesPattern };
