import { useMemo, useState } from 'react';
import { View } from 'react-native';
import Svg, { G, Path, Rect } from 'react-native-svg';
import { fixed } from '@/theme/tokens';
import { useTheme } from '@/theme/theme';

// Geometrie hřbetů z logo_rozsirene.svg (jednotky výšky H0) – stejně jako FuseView v redesignu.
const H0 = 23.366;
const BAR_W = 3.066 / H0;
const BAR_PITCH = 8.56 / H0;
const SLASH_LEAN = 10.475 / H0;
const SLASH_TOP_W = 3.393 / H0;
const SLASH_BOTTOM_W = 3.447 / H0;
const GAP_AFTER_BAR = 2.13 / H0;
const GAP_AFTER_SLASH = 2.457 / H0;
const PATTERN = '/|||/||/||||/||';
const FLAME =
  'M12 1C13.3 5.2 18.5 7.2 18.5 13.5A6.5 6.5 0 0 1 5.5 13.5C5.5 10.3 7.2 8.4 8.8 7.2C8.8 10 10.1 11.5 12 11.8C11.3 7.8 10.9 4.3 12 1Z';

type Spine = { d: string; center: number };

function buildSpines(width: number, h: number, top: number): Spine[] {
  const out: Spine[] = [];
  let x = 0;
  let i = 0;
  let prev = ' ';
  while (x < width) {
    const ch = PATTERN[i % PATTERN.length];
    if (i > 0) x += prev === '|' && ch === '|' ? (BAR_PITCH - BAR_W) * h : prev === '|' ? GAP_AFTER_BAR * h : GAP_AFTER_SLASH * h;
    let w: number;
    let d: string;
    if (ch === '|') {
      w = BAR_W * h;
      d = `M${x} ${top}h${w}v${h}h${-w}Z`;
    } else {
      w = (SLASH_LEAN + SLASH_TOP_W) * h;
      d = `M${x} ${top + h}L${x + SLASH_LEAN * h} ${top}L${x + w} ${top}L${x + SLASH_BOTTOM_W * h} ${top + h}Z`;
    }
    out.push({ d, center: x + w / 2 });
    x += w;
    prev = ch;
    i++;
  }
  return out;
}

/**
 * „Doutnák“ dne: řada knižních hřbetů, kterou během dne zprava doleva propaluje oheň.
 * progress 0 = půlnoc (oheň vpravo), 1 = konec dne. safe = dnes přečteno → celé v akcentu, bez ohně.
 */
export function Fuse({ progress, safe }: { progress: number; safe: boolean }) {
  const { c } = useTheme();
  const [width, setWidth] = useState(0);
  const height = 56;
  const h = 26;
  const top = height - h - 4;
  const spines = useMemo(() => (width ? buildSpines(width, h, top) : []), [width, top]);
  const p = Math.min(1, Math.max(0, progress));
  const frontX = width * (0.95 - 0.9 * p);
  const scale = 1.4 + p * 0.9;
  const size = 24 * scale;

  return (
    <View
      style={{ height }}
      onLayout={(e) => setWidth(e.nativeEvent.layout.width)}
      accessibilityElementsHidden
      importantForAccessibility="no-hide-descendants"
    >
      {width > 0 ? (
        <Svg width={width} height={height}>
          {spines.map((s, i) => (
            <Path key={i} d={s.d} fill={safe ? fixed.accent : s.center < frontX ? c.ink : c.decor} />
          ))}
          {safe ? null : (
            <G transform={`translate(${frontX - size / 2} ${top + h - size + 2}) scale(${scale})`}>
              <Rect x={4} y={6} width={16} height={18} fill={c.bg} />
              <Path d={FLAME} fill={c.accentInk} />
            </G>
          )}
        </Svg>
      ) : null}
    </View>
  );
}
