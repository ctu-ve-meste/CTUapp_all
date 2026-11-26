import { useState } from 'react';
import { Pressable, View } from 'react-native';
import { ReadingStatus } from '@/api/types';
import { Chip } from '@/components/Button';
import { Icon } from '@/components/Icon';
import { Sheet } from '@/components/Sheet';
import { T } from '@/components/Text';
import { useTheme } from '@/theme/theme';
import { fixed, fonts } from '@/theme/tokens';
import { t } from '@/i18n/cs';

export const STATUSES = [ReadingStatus.ChciCist, ReadingStatus.PraveCtu, ReadingStatus.Precteno] as const;

/** Tři čipy stavu (detail knihy). Jen 3 stavy – odebrání je samostatná akce (F3). */
export function StatusChips({ value, onChange }: { value: ReadingStatus | null; onChange: (s: ReadingStatus) => void }) {
  return (
    <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: 8 }} accessibilityRole="radiogroup">
      {STATUSES.map((s) => (
        <Chip key={s} label={t.status[s]} selected={value === s} onPress={() => onChange(s)} />
      ))}
    </View>
  );
}

/** Pilulka se stavem v řádku poličky; po klepnutí brandovaný spodní panel místo nativního Pickeru. */
export function StatusPill({ value, onChange }: { value: ReadingStatus; onChange: (s: ReadingStatus) => void }) {
  const { c } = useTheme();
  const [open, setOpen] = useState(false);
  return (
    <>
      <Pressable
        onPress={() => setOpen(true)}
        accessibilityRole="button"
        accessibilityLabel={`${t.policka.statusLabel}: ${t.status[value]}`}
        style={({ pressed }) => ({
          height: 36,
          paddingHorizontal: 14,
          borderRadius: 18,
          borderWidth: 1.5,
          borderColor: value === ReadingStatus.PraveCtu ? c.accentEdge : c.decor,
          backgroundColor: value === ReadingStatus.PraveCtu ? fixed.accent : c.card, // neprůhledná – viz BottomTabBar
          flexDirection: 'row',
          alignItems: 'center',
          gap: 4,
          alignSelf: 'flex-start',
          opacity: pressed ? 0.85 : 1,
        })}
      >
        <T
          style={{ fontFamily: fonts.head, fontSize: 13, lineHeight: 16 }}
          color={value === ReadingStatus.PraveCtu ? fixed.onAccent : c.ink}
        >
          {t.status[value]}
        </T>
        <Icon name="chevronD" size={16} color={value === ReadingStatus.PraveCtu ? fixed.onAccent : c.inkMuted} />
      </Pressable>
      <Sheet visible={open} onClose={() => setOpen(false)}>
        <T variant="kicker">{t.policka.statusLabel}</T>
        {STATUSES.map((s) => (
          <Pressable
            key={s}
            accessibilityRole="radio"
            accessibilityState={{ selected: s === value }}
            onPress={() => {
              setOpen(false);
              if (s !== value) onChange(s);
            }}
            style={({ pressed }) => ({
              minHeight: 52,
              flexDirection: 'row',
              alignItems: 'center',
              gap: 12,
              paddingHorizontal: 4,
              opacity: pressed ? 0.7 : 1,
            })}
          >
            <View style={{ width: 24 }}>{s === value ? <Icon name="check" color={c.accentInk} /> : null}</View>
            <T variant="h4">{t.status[s]}</T>
          </Pressable>
        ))}
      </Sheet>
    </>
  );
}
