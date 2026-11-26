import { create } from 'zustand';
import type { IconName } from '@/components/Icon';

export type DialogButton = { label: string; value: string; variant?: 'primary' | 'ghost' | 'danger' };

export type DialogSpec = {
  title: string;
  message?: string;
  icon?: IconName;
  buttons: DialogButton[];
  /** Hodnota při zavření tlačítkem zpět / klepnutím mimo. */
  cancelValue: string;
};

type DialogState = {
  dialog: (DialogSpec & { resolve: (v: string) => void }) | null;
  toast: { id: number; text: string; icon: IconName } | null;
  open: (spec: DialogSpec) => Promise<string>;
  close: (value: string) => void;
  showToast: (text: string, icon?: IconName) => void;
  hideToast: (id: number) => void;
};

let toastSeq = 0;

/** Stav vlastních dialogů a toastů (místo systémových Alertů). Nepersistuje se. */
export const useDialogStore = create<DialogState>((set, get) => ({
  dialog: null,
  toast: null,
  open: (spec) =>
    new Promise<string>((resolve) => {
      // Případný předchozí dialog se zavře jako zrušený.
      get().dialog?.resolve(get().dialog!.cancelValue);
      set({ dialog: { ...spec, resolve } });
    }),
  close: (value) => {
    const d = get().dialog;
    set({ dialog: null });
    d?.resolve(value);
  },
  showToast: (text, icon = 'check') => set({ toast: { id: ++toastSeq, text, icon } }),
  hideToast: (id) => {
    if (get().toast?.id === id) set({ toast: null });
  },
}));
