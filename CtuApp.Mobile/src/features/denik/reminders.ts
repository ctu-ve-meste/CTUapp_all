import * as Notifications from 'expo-notifications';
import { REMINDER_CHANNEL, notificationsSupported } from '@/lib/notifications';
import { t } from '@/i18n/cs';

const SMOKE_ID = 'reminder-smoke';
const CRITICAL_ID = 'reminder-critical';

/**
 * Lokální večerní připomínky (jako v MAUI): 19:00 „Cítíš ten kouř?“ a při nule kapek
 * ve 20:30 „Kritický stav!“. Plánuje se na dnešek, nebo na zítřek, pokud je dnes přečteno.
 * Jen když běží série (streak > 0).
 */
export async function scheduleReminders(params: { streak: number; freezes: number; readToday: boolean }): Promise<void> {
  if (!notificationsSupported) return;
  try {
    await Notifications.cancelScheduledNotificationAsync(SMOKE_ID).catch(() => {});
    await Notifications.cancelScheduledNotificationAsync(CRITICAL_ID).catch(() => {});
    if (params.streak <= 0) return;
    const perm = await Notifications.getPermissionsAsync();
    if (!perm.granted) return;

    const base = new Date();
    if (params.readToday) base.setDate(base.getDate() + 1);
    const at = (h: number, m: number) => {
      const d = new Date(base);
      d.setHours(h, m, 0, 0);
      return d;
    };
    const now = Date.now();

    const smoke = at(19, 0);
    if (smoke.getTime() > now) {
      await Notifications.scheduleNotificationAsync({
        identifier: SMOKE_ID,
        content: { title: t.denik.reminders.smokeTitle, body: t.denik.reminders.smokeBody },
        trigger: { type: Notifications.SchedulableTriggerInputTypes.DATE, date: smoke, channelId: REMINDER_CHANNEL },
      });
    }
    const critical = at(20, 30);
    if (params.freezes <= 0 && critical.getTime() > now) {
      await Notifications.scheduleNotificationAsync({
        identifier: CRITICAL_ID,
        content: { title: t.denik.reminders.criticalTitle, body: t.denik.reminders.criticalBody },
        trigger: { type: Notifications.SchedulableTriggerInputTypes.DATE, date: critical, channelId: REMINDER_CHANNEL },
      });
    }
  } catch {
    // ignore
  }
}
