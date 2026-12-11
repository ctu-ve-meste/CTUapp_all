import { useMemo, useState } from 'react';
import { View } from 'react-native';
import { Card } from '@/components/Layout';
import { IconButton } from '@/components/Button';
import { Icon } from '@/components/Icon';
import { T } from '@/components/Text';
import { todayKey, type DayKey } from '@/lib/dates';
import { useTheme } from '@/theme/theme';
import { fixed, fonts } from '@/theme/tokens';
import { t } from '@/i18n/cs';
import { monthGrid } from './logic';

export function Calendar({ readDays, freezedDays }: { readDays: DayKey[]; freezedDays: DayKey[] }) {
  const { c } = useTheme();
  const now = new Date();
  const [ym, setYm] = useState({ y: now.getFullYear(), m: now.getMonth() });
  const cells = useMemo(() => monthGrid(ym.y, ym.m), [ym]);
  const read = useMemo(() => new Set(readDays), [readDays]);
  const frozen = useMemo(() => new Set(freezedDays), [freezedDays]);
  const today = todayKey();

  const shift = (delta: number) =>
    setYm(({ y, m }) => {
      const d = new Date(y, m + delta, 1);
      return { y: d.getFullYear(), m: d.getMonth() };
    });

  const rows: (typeof cells)[] = [];
  for (let i = 0; i < cells.length; i += 7) rows.push(cells.slice(i, i + 7));

  return (
    <Card style={{ paddingHorizontal: 12, paddingTop: 8, paddingBottom: 16, gap: 8 }}>
      <View style={{ flexDirection: 'row', alignItems: 'center' }}>
        <IconButton icon="chevronL" label={t.denik.prevMonth} onPress={() => shift(-1)} />
        <T
          style={{ flex: 1, textAlign: 'center', fontFamily: fonts.bodyItalic, fontSize: 22, lineHeight: 30 }}
          accessibilityRole="header"
          accessibilityLiveRegion="polite"
        >
          {`${t.denik.months[ym.m]} ${ym.y}`}
        </T>
        <IconButton icon="chevronR" label={t.denik.nextMonth} onPress={() => shift(1)} />
      </View>

      <View style={{ flexDirection: 'row', gap: 4 }}>
        {t.denik.weekdays.map((d) => (
          <T key={d} variant="meta" center maxFontSizeMultiplier={1.2} style={{ flex: 1, fontSize: 12 }}>
            {d}
          </T>
        ))}
      </View>

      <View style={{ gap: 4 }}>
        {rows.map((row, ri) => (
          <View key={ri} style={{ flexDirection: 'row', gap: 4 }}>
            {row.map((cell) => {
              const isRead = read.has(cell.key);
              const isFrozen = !isRead && frozen.has(cell.key);
              const isToday = cell.key === today;
              return (
                <View
                  key={cell.key}
                  accessible
                  accessibilityLabel={[
                    `${cell.day}. ${t.denik.months[ym.m]}`,
                    isRead ? t.denik.legendRead : isFrozen ? t.denik.legendFrozen : cell.inMonth && cell.key < today ? t.denik.legendMissed : '',
                    isToday ? t.denik.legendToday : '',
                  ]
                    .filter(Boolean)
                    .join(', ')}
                  style={{
                    flex: 1,
                    minHeight: 40,
                    borderRadius: 8,
                    alignItems: 'center',
                    justifyContent: 'center',
                    opacity: cell.inMonth ? 1 : 0.4,
                    backgroundColor: isRead ? fixed.accent : c.card, // neprůhledná – viz BottomTabBar
                    borderWidth: isToday ? 2 : isRead ? c.accentEdgeWidth && 1 : isFrozen ? 1.5 : 0,
                    borderStyle: isFrozen && !isToday ? 'dashed' : 'solid',
                    borderColor: isToday ? (isRead ? c.accentEdge : c.ink) : isRead ? c.accentEdge : c.inkMuted,
                  }}
                >
                  <T
                    maxFontSizeMultiplier={1.3}
                    style={{ fontFamily: fonts.head, fontSize: 15, lineHeight: 18 }}
                    color={isRead ? fixed.onAccent : cell.inMonth ? c.ink : c.inkMuted}
                  >
                    {cell.day}
                  </T>
                  {isRead ? (
                    <View style={{ position: 'absolute', bottom: 1 }}>
                      <Icon name="check" color={fixed.onAccent} size={10} strokeWidth={3} />
                    </View>
                  ) : null}
                  {isFrozen ? (
                    <View style={{ position: 'absolute', bottom: 2 }}>
                      <Icon name="drop" color={c.inkMuted} size={10} strokeWidth={2.5} />
                    </View>
                  ) : null}
                </View>
              );
            })}
          </View>
        ))}
      </View>

      <View style={{ flexDirection: 'row', flexWrap: 'wrap', marginTop: 10, marginLeft: 2 }}>
        <Legend label={t.denik.legendRead} box={{ backgroundColor: fixed.accent, borderColor: c.accentEdge, borderWidth: 1 }} />
        <Legend label={t.denik.legendFrozen} box={{ borderColor: c.inkMuted, borderWidth: 1.5, borderStyle: 'dashed' }} />
        <Legend label={t.denik.legendToday} box={{ borderColor: c.ink, borderWidth: 2 }} />
      </View>
    </Card>
  );
}

function Legend({ label, box }: { label: string; box: object }) {
  return (
    <View style={{ flexDirection: 'row', alignItems: 'center', gap: 6, marginRight: 16, marginBottom: 6 }}>
      <View style={[{ width: 14, height: 14, borderRadius: 3 }, box]} />
      <T variant="meta">{label}</T>
    </View>
  );
}
