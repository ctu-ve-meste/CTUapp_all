import { nextReminderPrompt } from '@/features/denik/reminderOffer';
import { frozenDaysAfterRead, monthGrid } from '@/features/denik/logic';

import { pickBatch, swipeDecision } from '@/features/seznamka/store';

describe('frozenDaysAfterRead', () => {
  it('vynechané dny zachráněné kapkami', () => {
    expect(
      frozenDaysAfterRead({ prevLastRead: '2026-11-20', prevStreak: 5, newStreak: 6, prevFreezes: 2, today: '2026-11-23' }),
    ).toEqual(['2026-11-21', '2026-11-22']);
  });
  it('bez mezery nic', () => {
    expect(frozenDaysAfterRead({ prevLastRead: '2026-11-22', prevStreak: 5, newStreak: 6, prevFreezes: 2, today: '2026-11-23' })).toEqual([]);
  });
  it('série spadla → nic nezachráněno', () => {
    expect(frozenDaysAfterRead({ prevLastRead: '2026-11-10', prevStreak: 5, newStreak: 1, prevFreezes: 1, today: '2026-11-23' })).toEqual([]);
  });
});

describe('monthGrid', () => {
  it('listopad 2026 začíná nedělí → 6 dní z října, 5 nebo 6 týdnů', () => {
    const g = monthGrid(2026, 10);
    expect(g[0]).toEqual({ key: '2026-10-26', day: 26, inMonth: false });
    expect(g[6]).toEqual({ key: '2026-11-01', day: 1, inMonth: true });
    expect(g.length % 7).toBe(0);
    expect(g.filter((c) => c.inMonth)).toHaveLength(30);
  });
  it('únor 2027 od pondělí = 4 týdny', () => {
    expect(monthGrid(2027, 1)).toHaveLength(28);
  });
});

describe('seznamka', () => {
  it('várka vynechá dnes viděné a má max 15', () => {
    const ids = Array.from({ length: 40 }, (_, i) => i + 1);
    const batch = pickBatch(ids, [1, 2, 3]);
    expect(batch).toHaveLength(15);
    expect(batch.some((id) => [1, 2, 3].includes(id))).toBe(false);
  });
  it('práh swipu ~15 % šířky nebo švihnutí', () => {
    expect(swipeDecision(50, 0, 300)).toBe(1);
    expect(swipeDecision(30, 0, 300)).toBe(0);
    expect(swipeDecision(-60, 0, 300)).toBe(-1);
    expect(swipeDecision(20, 1200, 300)).toBe(1);
    expect(swipeDecision(5, 1200, 300)).toBe(0);
  });
});

describe('nabídka připomínky', () => {
  it('Teď ne poprvé → later, podruhé → done; Ano → done', () => {
    expect(nextReminderPrompt('pending', false)).toBe('later');
    expect(nextReminderPrompt('later', false)).toBe('done');
    expect(nextReminderPrompt('pending', true)).toBe('done');
  });
});
