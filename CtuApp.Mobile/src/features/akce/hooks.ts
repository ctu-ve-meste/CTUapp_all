import { useMemo, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { endpoints } from '@/api/endpoints';
import { qk } from '@/api/queryClient';
import { useAppStore } from '@/state/app';
import { t } from '@/i18n/cs';
import { buildFilterChips, defaultFilters, filterAkce, quickFilterAkce, sortAkce, type QuickFilter } from './logic';

/**
 * Akce a filtry se načítají vždy, nezávisle na oprávnění k poloze (F1).
 * Persistovaná cache = poslední data i offline.
 */
export function useAkceData() {
  const akce = useQuery({ queryKey: qk.akce, queryFn: endpoints.akce });
  const filters = useQuery({ queryKey: qk.filters, queryFn: endpoints.filters, staleTime: 60 * 60_000 });
  const stored = useAppStore((s) => s.akceFilters);
  const setStored = useAppStore((s) => s.setAkceFilters);

  const chips = useMemo(
    () => buildFilterChips(akce.data ?? [], filters.data ?? [], t.akce.rocnik),
    [akce.data, filters.data],
  );
  const active = useMemo(() => {
    const valid = new Set(chips.map((c) => c.id));
    const base = stored ?? defaultFilters(chips);
    return base.filter((id) => valid.has(id));
  }, [stored, chips]);
  const [quick, setQuick] = useState<QuickFilter | null>(null);
  const visible = useMemo(
    () => sortAkce(quick ? quickFilterAkce(akce.data ?? [], quick) : filterAkce(akce.data ?? [], active)),
    [akce.data, active, quick],
  );

  const toggle = (id: string) => setStored(active.includes(id) ? active.filter((x) => x !== id) : [...active, id]);

  const toggleQuick = (q: QuickFilter) => setQuick((cur) => (cur === q ? null : q));

  return { akce, filters, chips, active, visible, toggle, quick, toggleQuick };
}

export function useAkceById(id: number) {
  const { data, isPending, isError, refetch } = useQuery({ queryKey: qk.akce, queryFn: endpoints.akce });
  return { akce: data?.find((a) => a.id === id), isPending, isError, refetch };
}
