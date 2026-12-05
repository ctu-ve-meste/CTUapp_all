import * as Notifications from 'expo-notifications';
import { confirm, toast } from '@/lib/dialog';
import { ensureNotificationPermission, notificationsSupported } from '@/lib/notifications';
import { useAppStore, type ReminderPrompt } from '@/state/app';
import { t } from '@/i18n/cs';

/** Další stav nabídky po odpovědi: „Teď ne“ poprvé → later (zkusit po 1. Čtu), podruhé → done. */
export function nextReminderPrompt(current: ReminderPrompt, accepted: boolean): ReminderPrompt {
  if (accepted) return 'done';
  return current === 'pending' ? 'later' : 'done';
}

let open = false;

/**
 * Nabídka večerní připomínky (BUGS 17): vlastní dialog až po tutoriálu Deníku, systémový dotaz na
 * oznámení až po „Ano“. Pokud už oprávnění je, nic se neptá. Vrací true, když jsou připomínky povolené.
 */
export async function offerReminders(trigger: 'tutorial' | 'firstRead'): Promise<boolean> {
  const store = useAppStore.getState();
  const state = store.reminderPrompt;
  if (!notificationsSupported) {
    if (state !== 'done') store.setReminderPrompt('done');
    return false;
  }
  if (state === 'done' || open) return false;
  if (trigger === 'tutorial' && state !== 'pending') return false;
  if (trigger === 'firstRead' && state !== 'later') return false;

  try {
    const perm = await Notifications.getPermissionsAsync();
    if (perm.granted) {
      store.setReminderPrompt('done');
      return true;
    }
    if (!perm.canAskAgain) {
      store.setReminderPrompt('done');
      return false;
    }
  } catch {
    return false;
  }

  open = true;
  try {
    const yes = await confirm({
      title: t.denik.reminderOffer.title,
      message: t.denik.reminderOffer.text,
      confirmLabel: t.denik.reminderOffer.yes,
      cancelLabel: t.denik.reminderOffer.no,
      icon: 'diary',
    });
    useAppStore.getState().setReminderPrompt(nextReminderPrompt(state, yes));
    if (!yes) return false;
    const granted = await ensureNotificationPermission();
    if (granted) toast(t.denik.reminderOffer.enabled, 'check');
    return granted;
  } finally {
    open = false;
  }
}
