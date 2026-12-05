/* global jest */
import * as Notifications from 'expo-notifications';
import { addDays, diffDays, serverDayToKey, todayKey } from '@/lib/dates';
import { frozenDaysAfterRead } from '@/features/denik/logic';
import { isReadToday, useDenikStore } from '@/features/denik/store';
import { scheduleReminders } from '@/features/denik/reminders';

jest.mock('expo-notifications', () => ({
  cancelScheduledNotificationAsync: jest.fn(() => Promise.resolve()),
  getPermissionsAsync: jest.fn(() => Promise.resolve({ granted: true })),
  scheduleNotificationAsync: jest.fn(() => Promise.resolve('id')),
  setNotificationHandler: jest.fn(),
  setNotificationChannelAsync: jest.fn(() => Promise.resolve()),
  SchedulableTriggerInputTypes: { DATE: 'date' },
  AndroidImportance: { DEFAULT: 3, HIGH: 4 },
}));

const dto = (currentStreak: number, currentFreezes: number, lastReadDay: string) => ({ currentStreak, currentFreezes, lastReadDay });

describe('den čtení (Europe/Prague)', () => {
  it('0:30 u nás je už nový den, i když v UTC je ještě předchozí', () => {
    // 5. 12. 23:30 UTC = 6. 12. 0:30 SEČ
    expect(todayKey(new Date('2026-12-05T23:30:00Z'))).toBe('2026-12-06');
    expect(todayKey(new Date('2026-12-05T22:59:00Z'))).toBe('2026-12-05');
    // léto: 22:30 UTC = 0:30 SELČ
    expect(todayKey(new Date('2026-07-10T22:30:00Z'))).toBe('2026-07-11');
  });

  it('serverDayToKey bere jen datum (server posílá půlnoc UTC pražského dne)', () => {
    expect(serverDayToKey('2026-12-06T00:00:00Z')).toBe('2026-12-06');
    expect(serverDayToKey('2026-12-06T00:00:00')).toBe('2026-12-06');
    expect(serverDayToKey(null)).toBeNull();
    expect(serverDayToKey('nesmysl')).toBeNull();
  });

  it('počítání dnů přes přechod na letní i zimní čas', () => {
    expect(diffDays('2026-03-28', '2026-03-30')).toBe(2);
    expect(addDays('2026-03-28', 1)).toBe('2026-03-29');
    expect(addDays('2026-03-29', 1)).toBe('2026-03-30');
    expect(diffDays('2026-10-24', '2026-10-26')).toBe(2);
    expect(addDays('2026-10-25', 1)).toBe('2026-10-26');
  });
});

describe('frozenDaysAfterRead', () => {
  it('zachráněné dny se ukážou, i když server už poslal kapky snížené (po synchronizaci)', () => {
    // GET vrátil sérii 5 a 0 kapek (1 kapka spotřebovaná za 21. 11.), pak „Čtu“ → 6
    expect(frozenDaysAfterRead({ prevLastRead: '2026-11-20', prevStreak: 5, newStreak: 6, today: '2026-11-22' })).toEqual(['2026-11-21']);
  });
  it('nová série (spadla na 1) → nic', () => {
    expect(frozenDaysAfterRead({ prevLastRead: '2026-11-20', prevStreak: 5, newStreak: 1, today: '2026-11-25' })).toEqual([]);
  });
  it('bez předchozí série → nic', () => {
    expect(frozenDaysAfterRead({ prevLastRead: '2026-11-20', prevStreak: 0, newStreak: 1, today: '2026-11-25' })).toEqual([]);
  });
});

describe('store deníku', () => {
  beforeEach(() => useDenikStore.getState().reset());

  it('víc „Čtu“ za den: den v kalendáři jen jednou', () => {
    const s = useDenikStore.getState();
    s.applyRead(dto(1, 1, '2026-12-06T00:00:00Z'), '2026-12-06');
    useDenikStore.getState().applyRead(dto(1, 1, '2026-12-06T00:00:00Z'), '2026-12-06');
    const st = useDenikStore.getState();
    expect(st.readDays).toEqual(['2026-12-06']);
    expect(st.streak).toBe(1);
    expect(isReadToday(st, '2026-12-06')).toBe(true);
    expect(isReadToday(st, '2026-12-07')).toBe(false);
  });

  it('kapkou zachráněný den se v kalendáři označí', () => {
    useDenikStore.getState().applyRead(dto(5, 1, '2026-12-04T00:00:00Z'), '2026-12-04');
    // synchronizace 6. 12.: server odečetl kapku za 5. 12.
    useDenikStore.getState().applyServer(dto(5, 0, '2026-12-04T00:00:00Z'));
    useDenikStore.getState().applyRead(dto(6, 0, '2026-12-06T00:00:00Z'), '2026-12-06');
    const st = useDenikStore.getState();
    expect(st.freezedDays).toEqual(['2026-12-05']);
    expect(st.readDays).toEqual(['2026-12-04', '2026-12-06']);
  });

  it('applyServer: dnešní čtení ze serveru (např. po přeinstalaci) se ukáže jako přečtené', () => {
    jest.useFakeTimers().setSystemTime(new Date('2026-12-05T23:30:00Z')); // 0:30 6. 12. u nás
    useDenikStore.getState().applyServer(dto(3, 1, '2026-12-06T00:00:00Z'));
    expect(isReadToday(useDenikStore.getState(), todayKey())).toBe(true);
    jest.useRealTimers();
  });

  it('applyServer: včerejší čtení neoznačí dnešek', () => {
    jest.useFakeTimers().setSystemTime(new Date('2026-12-06T10:00:00Z'));
    useDenikStore.getState().applyServer(dto(3, 1, '2026-12-05T00:00:00Z'));
    expect(isReadToday(useDenikStore.getState(), todayKey())).toBe(false);
    jest.useRealTimers();
  });
});

describe('večerní připomínky', () => {
  const schedule = Notifications.scheduleNotificationAsync as jest.Mock;
  const cancel = Notifications.cancelScheduledNotificationAsync as jest.Mock;
  const times = () => schedule.mock.calls.map((c) => (c[0].trigger.date as Date).toISOString());

  beforeEach(() => {
    jest.useFakeTimers();
    schedule.mockClear();
    cancel.mockClear();
  });
  afterEach(() => jest.useRealTimers());

  it('nepřečteno, bez kapek: dnes 19:00 a 20:30 místního času', async () => {
    jest.setSystemTime(new Date('2026-12-06T09:00:00Z'));
    await scheduleReminders({ streak: 3, freezes: 0, readToday: false });
    expect(times()).toEqual(['2026-12-06T18:00:00.000Z', '2026-12-06T19:30:00.000Z']);
  });

  it('s kapkami jen 19:00', async () => {
    jest.setSystemTime(new Date('2026-12-06T09:00:00Z'));
    await scheduleReminders({ streak: 3, freezes: 2, readToday: false });
    expect(times()).toEqual(['2026-12-06T18:00:00.000Z']);
  });

  it('po přečtení se dnešní zruší a naplánují na zítřek', async () => {
    jest.setSystemTime(new Date('2026-12-06T09:00:00Z'));
    await scheduleReminders({ streak: 3, freezes: 0, readToday: true });
    expect(cancel).toHaveBeenCalledTimes(2);
    expect(times()).toEqual(['2026-12-07T18:00:00.000Z', '2026-12-07T19:30:00.000Z']);
  });

  it('po 19:00 se dnešní kouř už neplánuje', async () => {
    jest.setSystemTime(new Date('2026-12-06T18:30:00Z')); // 19:30 u nás
    await scheduleReminders({ streak: 3, freezes: 0, readToday: false });
    expect(times()).toEqual(['2026-12-06T19:30:00.000Z']);
  });

  it('den přechodu na letní čas: 19:00 SELČ = 17:00 UTC', async () => {
    jest.setSystemTime(new Date('2026-03-29T08:00:00Z'));
    await scheduleReminders({ streak: 3, freezes: 1, readToday: false });
    expect(times()).toEqual(['2026-03-29T17:00:00.000Z']);
  });

  it('bez série nic', async () => {
    jest.setSystemTime(new Date('2026-12-06T09:00:00Z'));
    await scheduleReminders({ streak: 0, freezes: 0, readToday: false });
    expect(schedule).not.toHaveBeenCalled();
  });
});
