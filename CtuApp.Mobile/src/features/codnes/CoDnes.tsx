import { Pressable, View } from 'react-native';
import { useQuery } from '@tanstack/react-query';
import { authorsText, endpoints } from '@/api/endpoints';
import { qk } from '@/api/queryClient';
import { ReadingStatus, type AkceDto, type BookDto } from '@/api/types';
import { Card } from '@/components/Layout';
import { Icon } from '@/components/Icon';
import { T } from '@/components/Text';
import { StatusBadge } from '@/features/akce/components';
import { sortAkce, eventStatus } from '@/features/akce/logic';
import { useShelf } from '@/features/books/hooks';
import { formatEventDate, parseApiDate } from '@/lib/dates';
import { pushOnce } from '@/lib/navigation';
import { useAppStore } from '@/state/app';
import { useTheme } from '@/theme/theme';
import { t } from '@/i18n/cs';
import { demoBook, demoEvent } from './demo';

/** Nejbližší akce, která ještě neproběhla (probíhající nebo budoucí). */
export function nextEvent(akce: AkceDto[], now: Date = new Date()): AkceDto | null {
  return sortAkce(akce.filter((a) => eventStatus(a.datum, now).kind !== 'past'), now)[0] ?? null;
}

/** Právě čtená kniha (nejnověji přidaná se stavem „Právě čtu“). */
export function currentBook(shelf: BookDto[]): BookDto | null {
  return shelf.find((b) => b.statusIndex === ReadingStatus.PraveCtu) ?? null;
}

/** „Co dnes“: karta nahoře v Deníku. Bez akce a rozečtené knihy se vůbec neukáže. */
export function CoDnes() {
  const { c } = useTheme();
  const demo = useAppStore((s) => s.demoCoDnes);
  const akceQ = useQuery({ queryKey: qk.akce, queryFn: endpoints.akce });
  const shelfQ = useShelf();
  const event = demo ? demoEvent() : nextEvent(akceQ.data ?? []);
  const book = demo ? demoBook : currentBook(shelfQ.data ?? []);
  if (!event && !book) return null;

  return (
    <Card style={{ gap: 14, marginTop: 8, marginBottom: 20 }}>
      <T variant="kicker">{t.codnes.kicker}</T>
      {book ? (
        <Row
          icon="bookOpen"
          label={t.codnes.reading}
          title={book.title}
          sub={authorsText(book, t.common.unknownAuthor)}
          onPress={demo ? undefined : () => pushOnce({ pathname: '/kniha/[id]', params: { id: String(book.id) } })}
        />
      ) : null}
      {book && event ? <View style={{ height: 1, backgroundColor: c.line }} /> : null}
      {event ? (
        <Row
          icon="pin"
          label={t.codnes.nextEvent}
          title={event.nazev}
          sub={formatEventDate(parseApiDate(event.datum))}
          badge={<StatusBadge datum={event.datum} />}
          onPress={demo ? undefined : () => pushOnce({ pathname: '/akce/[id]', params: { id: String(event.id) } })}
        />
      ) : null}
    </Card>
  );
}

function Row({
  icon,
  label,
  title,
  sub,
  badge,
  onPress,
}: {
  icon: 'bookOpen' | 'pin';
  label: string;
  title: string;
  sub: string;
  badge?: React.ReactNode;
  onPress?: () => void;
}) {
  const { c } = useTheme();
  return (
    <Pressable
      onPress={onPress}
      disabled={!onPress}
      accessibilityRole={onPress ? 'button' : 'text'}
      accessibilityLabel={`${label}: ${title}, ${sub}`}
      style={{ flexDirection: 'row', alignItems: 'center', gap: 12, minHeight: 48 }}
    >
      <Icon name={icon} color={c.ink} size={22} />
      <View style={{ flex: 1, gap: 2 }}>
        <T variant="meta">{label}</T>
        <T variant="h4" numberOfLines={2}>
          {title}
        </T>
        <View style={{ flexDirection: 'row', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
          <T variant="small" color={c.inkMuted}>
            {sub}
          </T>
          {badge}
        </View>
      </View>
      {onPress ? <Icon name="chevronR" color={c.inkMuted} size={20} /> : null}
    </Pressable>
  );
}
