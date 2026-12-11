import { useCallback, useEffect, useState } from 'react';
import { ScrollView, View } from 'react-native';
import { useFocusEffect } from 'expo-router';
import { Button } from '@/components/Button';
import { Icon } from '@/components/Icon';
import { AppHeader, Card, Notice, SectionHeading } from '@/components/Layout';
import { Screen } from '@/components/Screen';
import { T } from '@/components/Text';
import { TutorialOverlay } from '@/components/TutorialOverlay';
import { endpoints } from '@/api/endpoints';
import { Banner } from '@/features/banner/Banner';
import { CoDnes } from '@/features/codnes/CoDnes';
import { Calendar } from '@/features/denik/Calendar';
import { Fuse } from '@/features/denik/Fuse';
import { scheduleReminders } from '@/features/denik/reminders';
import { isReadToday, useDenikStore } from '@/features/denik/store';
import { useDenikSyncStatus } from '@/features/denik/useDenikSync';
import { dayProgress, todayKey } from '@/lib/dates';
import { showMessage } from '@/lib/dialog';
import { offerReminders } from '@/features/denik/reminderOffer';
import { useAppStore } from '@/state/app';
import { useTheme } from '@/theme/theme';
import { space } from '@/theme/tokens';
import { t } from '@/i18n/cs';

export default function Denik() {
  const { c } = useTheme();
  // Vše z lokálního úložiště – vykreslí se okamžitě, server se dotahuje na pozadí (BUGS B1).
  const streak = useDenikStore((s) => s.streak);
  const freezes = useDenikStore((s) => s.freezes);
  const readDays = useDenikStore((s) => s.readDays);
  const freezedDays = useDenikStore((s) => s.freezedDays);
  const localLastRead = useDenikStore((s) => s.localLastRead);
  const applyRead = useDenikStore((s) => s.applyRead);
  const syncFailed = useDenikSyncStatus((s) => s.failed);

  const [today, setToday] = useState(todayKey());
  const [progress, setProgress] = useState(dayProgress());
  const [sending, setSending] = useState(false);
  const readToday = isReadToday({ localLastRead }, today);

  // Doutnák se posouvá jen když je obrazovka vidět (žádný timer na pozadí – REDESIGN_FOLLOW_UP F10).
  useFocusEffect(
    useCallback(() => {
      const tick = () => {
        setProgress(dayProgress());
        setToday(todayKey());
      };
      tick();
      const id = setInterval(tick, 30_000);
      return () => clearInterval(id);
    }, []),
  );

  const tutorialSeen = useAppStore((s) => !!s.seenTutorials.denik);

  // Žádný systémový dotaz hned po startu (BUGS 17). Kdo tutoriál už viděl (stávající uživatel),
  // dostane nabídku jednou; nově se nabízí po „Rozumím“ v tutoriálu.
  useEffect(() => {
    if (!tutorialSeen) return;
    const id = setTimeout(() => {
      offerReminders('tutorial').finally(() => scheduleReminders({ streak, freezes, readToday }));
    }, 800);
    return () => clearTimeout(id);
  }, [tutorialSeen, streak, freezes, readToday]);

  const onRead = async () => {
    setSending(true);
    try {
      const dto = await endpoints.markRead();
      applyRead(dto, todayKey());
      // Po „Teď ne“ se připomínka nabídne ještě jednou po prvním přečteném dni.
      offerReminders('firstRead').then((ok) => {
        if (ok) scheduleReminders({ streak: dto.currentStreak, freezes: dto.currentFreezes, readToday: true });
      });
    } catch {
      showMessage(t.common.error, t.denik.readError);
    } finally {
      setSending(false);
    }
  };

  return (
    <Screen>
      <AppHeader />
      <ScrollView contentContainerStyle={{ paddingHorizontal: space.gutter, paddingBottom: 24 }}>
        <Banner />
        <SectionHeading kicker={t.denik.kicker} title={t.denik.title} />

        <View style={{ flexDirection: 'row', alignItems: 'flex-end', gap: 12, marginTop: 4 }}>
          <View style={{ flex: 1 }}>
            <T variant="number" accessibilityLabel={`${streak} ${t.denik.streakDays(streak)}`} numberOfLines={1} adjustsFontSizeToFit>
              {streak}
              <T variant="number" color={c.accentInk}>
                .
              </T>
            </T>
            <View style={{ flexDirection: 'row', alignItems: 'center', gap: 8, marginTop: -6 }}>
              <Icon name={streak >= 10 ? 'bookOpen' : 'bookClosed'} color={c.inkMuted} />
              <T variant="lead" color={c.inkMuted}>
                {t.denik.streakDays(streak)}
              </T>
            </View>
          </View>
          <Card style={{ paddingHorizontal: 14, paddingVertical: 10, alignItems: 'center', gap: 2 }}>
            <View style={{ flexDirection: 'row', alignItems: 'center', gap: 6 }} accessibilityLabel={`${freezes} ${t.denik.drops(freezes)}`}>
              <Icon name="drop" color={c.ink} />
              <T variant="h2">{freezes}</T>
            </View>
            <T variant="meta">{t.denik.drops(freezes)}</T>
          </Card>
        </View>

        <View style={{ marginTop: 20 }}>
          <Fuse progress={progress} safe={readToday} />
        </View>
        <T variant="meta" style={{ marginTop: 6 }}>
          {readToday ? t.denik.fuseSafe : t.denik.fuseCaption}
        </T>

        <Button
          variant={readToday ? 'readDone' : 'read'}
          label={readToday ? t.denik.done : sending ? t.denik.sending : t.denik.read}
          disabled={readToday}
          loading={sending}
          onPress={onRead}
          style={{ marginTop: 20, marginBottom: syncFailed ? 12 : 28 }}
        />
        {syncFailed ? (
          <View style={{ marginBottom: 16 }}>
            <Notice text={t.denik.syncFailed} />
          </View>
        ) : null}

        <CoDnes />

        <Calendar readDays={readDays} freezedDays={freezedDays} />
      </ScrollView>

      <TutorialOverlay
        id="denik"
        icon="diary"
        kicker={t.denik.tutorial.kicker}
        title={t.denik.tutorial.title}
        text={t.denik.tutorial.text}
        note={t.denik.tutorial.note}
      />
    </Screen>
  );
}
