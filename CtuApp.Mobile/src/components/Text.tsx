import { Text as RNText, type TextProps } from 'react-native';
import { typography, type TypographyVariant } from '@/theme/tokens';
import { useTheme } from '@/theme/theme';

/** Strop zvětšení systémového písma, ať se rozložení nerozpadne (WCAG: čitelnost do 200 %, layout drží do ~1,6×). */
export const MAX_FONT_SCALE = 1.6;

type Props = TextProps & {
  variant?: TypographyVariant;
  color?: string;
  center?: boolean;
};

/** Text s typografií z design tokenů. Barva podle varianty (Ink / InkMuted / AccentInk). */
export function T({ variant = 'body', color, center, style, ...rest }: Props) {
  const { c } = useTheme();
  const tok = typography[variant] as {
    fontFamily: string;
    fontSize: number;
    lineHeight?: number;
    letterSpacing?: number;
    muted?: boolean;
    accent?: boolean;
    textTransform?: 'uppercase';
  };
  const resolved = color ?? (tok.accent ? c.accentInk : tok.muted ? c.inkMuted : c.ink);
  return (
    <RNText
      maxFontSizeMultiplier={MAX_FONT_SCALE}
      {...rest}
      style={[
        {
          fontFamily: tok.fontFamily,
          fontSize: tok.fontSize,
          lineHeight: tok.lineHeight,
          letterSpacing: tok.letterSpacing,
          textTransform: tok.textTransform,
          color: resolved,
        },
        center && { textAlign: 'center' },
        style,
      ]}
    />
  );
}

/** Nadpis s žlutou (AccentInk) tečkou na konci – podpis brandu. Za ?, ! a … se tečka nepřidává. */
export function Heading({ children, variant = 'h1', style, ...rest }: Props & { children: string }) {
  const { c } = useTheme();
  return (
    <T variant={variant} style={style} accessibilityRole="header" {...rest}>
      {children}
      {/[?!.…]$/.test(children.trim()) ? null : <RNText maxFontSizeMultiplier={MAX_FONT_SCALE} style={{ color: c.accentInk }}>.</RNText>}
    </T>
  );
}
