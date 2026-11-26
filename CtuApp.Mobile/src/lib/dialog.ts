import type { IconName } from '@/components/Icon';
import { useDialogStore, type DialogButton } from '@/state/dialog';
import { t } from '@/i18n/cs';

/**
 * Dialogy a toasty v designu appky (žádné systémové Alerty).
 * Vykresluje je `DialogHost` v kořenovém layoutu.
 */

/** Krátké potvrzení akce („Zkopírováno“, „Uloženo“) – malá pilulka dole, sama zmizí. */
export function toast(text: string, icon?: IconName): void {
  useDialogStore.getState().showToast(text, icon);
}

/** Informace nebo chyba s tlačítkem OK. */
export function showMessage(title: string, message?: string, icon?: IconName): Promise<void> {
  return useDialogStore
    .getState()
    .open({ title, message, icon, buttons: [{ label: t.common.ok, value: 'ok' }], cancelValue: 'ok' })
    .then(() => undefined);
}

export async function confirm(opts: {
  title: string;
  message?: string;
  confirmLabel: string;
  cancelLabel?: string;
  destructive?: boolean;
  icon?: IconName;
}): Promise<boolean> {
  const buttons: DialogButton[] = [
    { label: opts.confirmLabel, value: 'yes', variant: opts.destructive ? 'danger' : 'primary' },
    { label: opts.cancelLabel ?? t.common.cancel, value: 'no', variant: 'ghost' },
  ];
  const v = await useDialogStore.getState().open({
    title: opts.title,
    message: opts.message,
    icon: opts.icon,
    buttons,
    cancelValue: 'no',
  });
  return v === 'yes';
}
