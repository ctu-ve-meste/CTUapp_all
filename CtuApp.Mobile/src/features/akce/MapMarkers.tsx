import { View } from 'react-native';
import Svg, { Circle, Path } from 'react-native-svg';
import { T } from '@/components/Text';
import { fixed, fonts, rocnikColor } from '@/theme/tokens';

export const PIN_W = 36;
export const PIN_H = 48;

/** Pin akce v barvě ročníku (černý obrys + tečka), podle pin_*.svg z redesignu. */
export function PinView({ rocnik }: { rocnik: string | null }) {
  return (
    <Svg width={PIN_W} height={PIN_H} viewBox="0 0 36 48">
      <Path
        d="M18 46.5C18 46.5 3 29.5 3 18A15 15 0 0 1 33 18C33 29.5 18 46.5 18 46.5Z"
        fill={rocnikColor(rocnik)}
        stroke={fixed.black}
        strokeWidth={2.5}
        strokeLinejoin="round"
      />
      <Circle cx={18} cy={18} r={5.5} fill={fixed.black} />
    </Svg>
  );
}

/** Shluk akcí: černý kruh se žlutým okrajem a bílým číslem (99+). */
export function ClusterView({ count }: { count: number }) {
  const size = count >= 10 ? 52 : 46;
  return (
    <View
      style={{
        width: size,
        height: size,
        borderRadius: size / 2,
        backgroundColor: fixed.black,
        borderWidth: 3,
        borderColor: fixed.accent,
        alignItems: 'center',
        justifyContent: 'center',
      }}
    >
      <T style={{ fontFamily: fonts.head, fontSize: 17, lineHeight: 20, color: fixed.white }}>{count > 99 ? '99+' : String(count)}</T>
    </View>
  );
}
