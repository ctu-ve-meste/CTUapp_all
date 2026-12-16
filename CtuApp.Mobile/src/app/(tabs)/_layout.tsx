import { useEffect, useState } from 'react';
import { router } from 'expo-router';
import { Tabs } from 'expo-router/js-tabs';
import { BottomTabBar } from '@/components/BottomTabBar';
import { useDenikSync } from '@/features/denik/useDenikSync';
import { startPushRegistration } from '@/lib/push';
import { useAppStore, type TabName } from '@/state/app';
import { safeNavigate } from '@/lib/navigation';
import { useTheme } from '@/theme/theme';

const TAB_PATHS: Record<TabName, '/' | '/policka' | '/seznamka' | '/akce'> = {
  index: '/',
  policka: '/policka',
  seznamka: '/seznamka',
  akce: '/akce',
};

export default function TabsLayout() {
  const { c } = useTheme();
  const setLastTab = useAppStore((s) => s.setLastTab);
  // Streak se synchronizuje při startu a návratu do popředí, nezávisle na tom, který tab je otevřený.
  useDenikSync();
  // Push: nativní FCM token → backend (po souhlasu, taby jsou dostupné jen se souhlasem).
  useEffect(() => {
    let stop: (() => void) | undefined;
    startPushRegistration().then((s) => (stop = s));
    return () => stop?.();
  }, []);
  // Poslední tab čteme při prvním renderu – dřív, než focus prvního tabu přepíše uloženou hodnotu.
  const [initialTab] = useState(() => useAppStore.getState().lastTab);

  // Po zabití procesu na pozadí se vrátíme na poslední tab (BUGS B10).
  useEffect(() => {
    if (initialTab === 'index' || !TAB_PATHS[initialTab]) return;
    // Router nemusí být hned po startu připojený: zkusíme to znovu, nejvýš ~2 s, pak zůstaneme na Deníku.
    let tries = 0;
    let id: ReturnType<typeof setTimeout>;
    const attempt = () => {
      if (safeNavigate(() => router.replace(TAB_PATHS[initialTab]))) return;
      if (++tries < 20) id = setTimeout(attempt, 100);
    };
    id = setTimeout(attempt, 0);
    return () => clearTimeout(id);
  }, [initialTab]);

  return (
    <Tabs
      tabBar={(props) => <BottomTabBar {...props} />}
      screenOptions={{ headerShown: false, sceneStyle: { backgroundColor: c.bg }, lazy: true }}
      screenListeners={({ route }) => ({
        focus: () => {
          if (route.name in TAB_PATHS) setLastTab(route.name as TabName);
        },
      })}
    >
      <Tabs.Screen name="index" />
      <Tabs.Screen name="policka" />
      <Tabs.Screen name="seznamka" />
      <Tabs.Screen name="akce" />
    </Tabs>
  );
}
