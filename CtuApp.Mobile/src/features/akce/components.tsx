import { Linking, Platform, Pressable, ScrollView, Share, View } from 'react-native';
import { Image } from 'expo-image';
import { akceImageUrl } from '@/api/endpoints';
import type { AkceDto } from '@/api/types';
import { Button, Chip } from '@/components/Button';
import { Icon } from '@/components/Icon';
import { T } from '@/components/Text';
import { formatEventDate, parseApiDate } from '@/lib/dates';
import { htmlToText } from '@/lib/html';
import { openUrl } from '@/lib/links';
import { useTheme } from '@/theme/theme';
import { fixed, fonts, radius, rocnikColor, space } from '@/theme/tokens';
import { t } from '@/i18n/cs';
import { calendarUrl, eventStatus, shareText, type FilterChip, type QuickFilter } from './logic';

const placeholder = require('../../../assets/images/placeholder.svg');

export function rocnikTag(a: AkceDto): string {
  const r = Number(a.rocnik);
  return Number.isFinite(r) && r > 0 ? t.akce.rocnik(String(r)) : t.akce.title;
}

export function StatusBadge({ datum }: { datum: string }) {
  const { c } = useTheme();
  const s = eventStatus(datum);
  let text: string;
  if (s.kind === 'past') text = t.akce.statusPast;
  else if (s.kind === 'live') text = t.akce.statusLive;
  else if (s.kind === 'tomorrow') text = t.akce.statusTomorrow;
  else if (s.kind === 'soon') text = s.minutes < 60 ? t.akce.statusInMinutes(s.minutes) : t.akce.statusInHours(Math.floor(s.minutes / 60), s.minutes % 60);
  else return null;
  const live = s.kind === 'live';
  const past = s.kind === 'past';
  return (
    <View
      style={{
        borderRadius: radius.sm,
        paddingHorizontal: 6,
        paddingVertical: 2,
        borderWidth: live ? c.accentEdgeWidth : 1.5,
        borderColor: live ? c.accentEdge : past ? c.inkMuted : c.ink,
        backgroundColor: live ? fixed.accent : 'transparent',
      }}
    >
      <T maxFontSizeMultiplier={1.3} accessibilityLabel={text} style={{ fontFamily: fonts.head, fontSize: 12, lineHeight: 15, letterSpacing: 0.5, textTransform: 'uppercase' }} color={live ? fixed.onAccent : past ? c.inkMuted : c.ink}>
        {text}
      </T>
    </View>
  );
}

export function RocnikDot({ rocnik, size = 10 }: { rocnik: string | null; size?: number }) {
  return <View style={{ width: size, height: size, borderRadius: size / 2, backgroundColor: rocnikColor(rocnik), borderWidth: 1, borderColor: fixed.black }} />;
}

/** Vodorovná řada filtrů: ročníky s barevnou tečkou + filtry z DB. */
export function FilterRow({
  chips,
  active,
  onToggle,
  quick,
  onQuick,
}: {
  chips: FilterChip[];
  active: string[];
  onToggle: (id: string) => void;
  quick?: QuickFilter | null;
  onQuick?: (q: QuickFilter) => void;
}) {
  return (
    <ScrollView
      horizontal
      showsHorizontalScrollIndicator={false}
      // flexShrink 0: v režimu Seznam by jinak FlatList (flex 1) řadu zmáčkl a čipy ořízl zespoda
      style={{ flexGrow: 0, flexShrink: 0 }}
      contentContainerStyle={{ gap: 8, paddingHorizontal: space.gutter, paddingVertical: 2 }}
    >
      {onQuick ? (
        <>
          <Chip label={t.akce.filterToday} selected={quick === 'today'} onPress={() => onQuick('today')} />
          <Chip label={t.akce.filterUpcoming} selected={quick === 'upcoming'} onPress={() => onQuick('upcoming')} />
        </>
      ) : null}
      {chips.map((ch) => (
        <Chip
          key={ch.id}
          label={ch.label}
          selected={!quick && active.includes(ch.id)}
          dotColor={ch.rocnik ? rocnikColor(ch.rocnik) : undefined}
          onPress={() => onToggle(ch.id)}
        />
      ))}
    </ScrollView>
  );
}

export function AkceListItem({ akce, onPress }: { akce: AkceDto; onPress: () => void }) {
  const { c } = useTheme();
  return (
    <Pressable
      onPress={onPress}
      accessibilityRole="button"
      accessibilityLabel={`${akce.nazev}, ${formatEventDate(parseApiDate(akce.datum))}`}
      style={({ pressed }) => ({
        flexDirection: 'row',
        alignItems: 'center',
        gap: 12,
        padding: 16,
        borderRadius: radius.card,
        borderWidth: 1,
        borderColor: c.line,
        backgroundColor: pressed ? c.cardRaised : c.card,
      })}
    >
      <View style={{ flex: 1, gap: 4 }}>
        <View style={{ flexDirection: 'row', alignItems: 'center', gap: 8 }}>
          <RocnikDot rocnik={akce.rocnik} />
          <T variant="kicker" style={{ fontSize: 12 }}>
            {rocnikTag(akce)}
          </T>
        </View>
        <T variant="h4" style={{ fontSize: 18, lineHeight: 23 }} numberOfLines={2}>
          {akce.nazev}
        </T>
        <View style={{ flexDirection: 'row', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
          <T variant="meta">{formatEventDate(parseApiDate(akce.datum))}</T>
          <StatusBadge datum={akce.datum} />
        </View>
      </View>
      <Icon name="chevronR" color={c.inkMuted} size={20} />
    </Pressable>
  );
}

/** Otevře navigaci v mapové aplikaci telefonu (Android geo: intent), jinak trasu na Mapy.com. */
export async function navigateTo(a: AkceDto) {
  const label = encodeURIComponent(a.nazev);
  const geo = `geo:${a.lat},${a.lng}?q=${a.lat},${a.lng}(${label})`;
  const web = `https://mapy.com/fnc/v1/route?end=${a.lng},${a.lat}&routeType=foot_fast`;
  if (Platform.OS === 'android') {
    try {
      await Linking.openURL(geo);
      return;
    } catch {
      // žádná mapová aplikace → web
    }
  }
  openUrl(web);
}

/** Obsah detailu akce – sdílený mezi stránkou detailu (ze seznamu) a spodním panelem (z pinu) (B7). */
export function AkceDetailContent({ akce }: { akce: AkceDto }) {
  const { c } = useTheme();
  const img = akceImageUrl(akce);
  const text = htmlToText(akce.popis);
  return (
    <View style={{ gap: 12 }}>
      <View style={{ flexDirection: 'row', alignItems: 'center', gap: 8 }}>
        <RocnikDot rocnik={akce.rocnik} size={12} />
        <T variant="kicker">{rocnikTag(akce)}</T>
      </View>
      <T variant="h2" accessibilityRole="header">
        {akce.nazev}
      </T>
      <View style={{ flexDirection: 'row', alignItems: 'center', gap: 10, flexWrap: 'wrap' }}>
        <T style={{ fontFamily: fonts.bodyItalic, fontSize: 16, lineHeight: 22 }} color={c.inkMuted}>
          {formatEventDate(parseApiDate(akce.datum))}
        </T>
        <StatusBadge datum={akce.datum} />
      </View>
      <View style={{ height: 196, borderRadius: radius.card, overflow: 'hidden', backgroundColor: c.cardRaised, borderWidth: 1, borderColor: c.line }}>
        <Image source={img ? { uri: img } : placeholder} placeholder={placeholder} style={{ flex: 1 }} contentFit="cover" cachePolicy="disk" transition={150} />
      </View>
      {text ? <T variant="bodyMuted">{text}</T> : null}
      <View style={{ gap: 10, marginTop: 4 }}>
        <Button label={t.akce.navigate} icon="navigate" onPress={() => navigateTo(akce)} />
        <Button label={t.akce.addToCalendar} variant="ghost" icon="document" onPress={() => openUrl(calendarUrl(akce, text))} />
        <Button
          label={t.common.share}
          variant="ghost"
          icon="external"
          onPress={() => Share.share({ message: shareText(akce, formatEventDate(parseApiDate(akce.datum))) }).catch(() => {})}
        />
        {akce.webUrl && /^https:\/\//i.test(akce.webUrl) ? (
          <Button label={t.akce.moreInfo} variant="ghost" icon="external" onPress={() => openUrl(akce.webUrl)} />
        ) : null}
      </View>
    </View>
  );
}
