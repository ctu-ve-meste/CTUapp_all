import { ActivityIndicator, Pressable, View, type StyleProp, type ViewStyle } from 'react-native';
import { fixed, fonts } from '@/theme/tokens';
import { useTheme } from '@/theme/theme';
import { T } from './Text';
import { Icon, type IconName } from './Icon';

type Variant = 'primary' | 'ghost' | 'danger' | 'read' | 'readDone';

type Props = {
  label: string;
  onPress?: () => void;
  variant?: Variant;
  small?: boolean;
  disabled?: boolean;
  loading?: boolean;
  icon?: IconName;
  style?: StyleProp<ViewStyle>;
  accessibilityLabel?: string;
};

/** Tlačítka podle Controls.xaml: Primary (žlutá), Ghost (obrys), Danger, Read (velké „Čtu“). */
export function Button({ label, onPress, variant = 'primary', small, disabled, loading, icon, style, accessibilityLabel }: Props) {
  const { c } = useTheme();
  const isRead = variant === 'read' || variant === 'readDone';
  const height = isRead ? 60 : small ? 44 : 52;
  const fontSize = isRead ? 20 : small ? 15 : 17;

  let bg: string = fixed.accent;
  let fg: string = fixed.onAccent;
  let borderColor: string = c.accentEdge;
  let borderWidth = c.accentEdgeWidth;

  if (variant === 'ghost') {
    bg = 'transparent';
    fg = c.ink;
    borderColor = c.ink;
    borderWidth = 2;
  } else if (variant === 'danger') {
    bg = 'transparent';
    fg = c.danger;
    borderColor = c.danger;
    borderWidth = 2;
  } else if (variant === 'readDone') {
    // Stejné tlačítko se přepíná ze žluté výplně – neprůhledná barva podkladu, ne 'transparent'
    // (na Androidu by se jinak ztratilo zaoblení, viz BottomTabBar).
    bg = c.bg;
    fg = c.accentInk;
    borderColor = c.accentInk;
    borderWidth = 2;
  }
  if (disabled && variant !== 'readDone') {
    bg = c.cardRaised;
    fg = c.inkMuted;
    borderWidth = 0;
  }

  return (
    <Pressable
      onPress={onPress}
      disabled={disabled || loading}
      accessibilityRole="button"
      accessibilityLabel={accessibilityLabel ?? label}
      accessibilityState={{ disabled: !!disabled, busy: !!loading }}
      style={({ pressed }) => [
        {
          height,
          minHeight: height,
          borderRadius: height / 2,
          paddingHorizontal: small ? 16 : 24,
          backgroundColor: bg,
          borderColor,
          borderWidth,
          alignItems: 'center',
          justifyContent: 'center',
          flexDirection: 'row',
          gap: 8,
          opacity: pressed ? 0.85 : 1,
        },
        style,
      ]}
    >
      {loading ? (
        <ActivityIndicator color={fg} />
      ) : (
        <>
          {icon ? <Icon name={icon} color={fg} size={small ? 18 : 20} /> : null}
          <T style={{ fontFamily: fonts.head, fontSize, lineHeight: fontSize * 1.25, color: fg }} numberOfLines={1}>
            {label}
          </T>
        </>
      )}
    </Pressable>
  );
}

/** Kulaté ikonové tlačítko 48×48 (IconButton z redesignu). */
export function IconButton({
  icon,
  onPress,
  label,
  filled,
  size = 48,
  iconSize = 24,
  color,
}: {
  icon: IconName;
  onPress?: () => void;
  label: string;
  filled?: boolean;
  size?: number;
  iconSize?: number;
  color?: string;
}) {
  const { c } = useTheme();
  return (
    <Pressable
      onPress={onPress}
      accessibilityRole="button"
      accessibilityLabel={label}
      hitSlop={4}
      style={({ pressed }) => ({
        width: size,
        height: size,
        borderRadius: size / 2,
        alignItems: 'center',
        justifyContent: 'center',
        // Pozadí se při stisku nemění (na Androidu by z kulatého tlačítka mohl zbýt čtverec) – jen průhlednost.
        backgroundColor: filled ? fixed.accent : 'transparent',
        opacity: pressed ? 0.55 : 1,
        borderWidth: filled ? c.accentEdgeWidth : 0,
        borderColor: c.accentEdge,
      })}
    >
      <Icon name={icon} color={filled ? fixed.onAccent : (color ?? c.ink)} size={iconSize} />
    </Pressable>
  );
}

/** Čip (filtr, stav knihy). Volitelná barevná tečka ročníku. */
export function Chip({
  label,
  selected,
  onPress,
  dotColor,
  surface,
  grow,
}: {
  label: string;
  selected?: boolean;
  onPress?: () => void;
  dotColor?: string;
  /** Barva podkladu, na kterém čip leží (nevybraný čip má tuto neprůhlednou barvu místo 'transparent'). */
  surface?: string;
  /** Roztáhnout čip do volného místa (řada pevných filtrů přes celou šířku). */
  grow?: boolean;
}) {
  const { c } = useTheme();
  return (
    <Pressable
      onPress={onPress}
      accessibilityRole="button"
      accessibilityState={{ selected: !!selected }}
      style={({ pressed }) => ({
        height: 40,
        borderRadius: 20,
        paddingHorizontal: grow ? 12 : 16,
        flexGrow: grow ? 1 : 0,
        justifyContent: 'center',
        flexDirection: 'row',
        alignItems: 'center',
        gap: 8,
        backgroundColor: selected ? fixed.accent : (surface ?? c.bg),
        overflow: 'hidden',
        borderWidth: 1.5,
        borderColor: selected ? c.accentEdge : c.decor,
        opacity: pressed ? 0.85 : 1,
      })}
    >
      {dotColor ? (
        <View
          style={{
            width: 12,
            height: 12,
            borderRadius: 6,
            backgroundColor: dotColor,
            borderWidth: selected ? 1.5 : 0,
            borderColor: fixed.black,
          }}
        />
      ) : null}
      <T variant="label" color={selected ? fixed.onAccent : c.ink} numberOfLines={1}>
        {label}
      </T>
    </Pressable>
  );
}
