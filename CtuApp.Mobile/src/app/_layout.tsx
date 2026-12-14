import { useEffect } from 'react';
import { resumePendingTransfer } from '@/features/transfer/claim';
import { View } from 'react-native';
import { Stack } from 'expo-router';
import * as SplashScreen from 'expo-splash-screen';
import { StatusBar } from 'expo-status-bar';
import * as SystemUI from 'expo-system-ui';
import { useFonts } from 'expo-font';
import { GestureHandlerRootView } from 'react-native-gesture-handler';
import { SafeAreaProvider } from 'react-native-safe-area-context';
import { PersistQueryClientProvider } from '@tanstack/react-query-persist-client';
import { DialogHost } from '@/components/DialogHost';
import { queryClient, queryPersister, PERSIST_MAX_AGE } from '@/api/queryClient';
import { useAppStore } from '@/state/app';
import { useDenikStore } from '@/features/denik/store';
import { useSeznamkaStore } from '@/features/seznamka/store';
import { useHydrated } from '@/state/hydration';
import { useTheme } from '@/theme/theme';
import { initSentry, Sentry } from '@/lib/sentry';

SplashScreen.preventAutoHideAsync().catch(() => {});

function RootStack() {
  const agreed = useAppStore((s) => s.agreedToLegal);
  const { c, scheme } = useTheme();

  useEffect(() => {
    SystemUI.setBackgroundColorAsync(c.bg).catch(() => {});
  }, [c.bg]);

  // Přerušený přenos na nový telefon (výpadek sítě, pád) se po startu dokončí.
  useEffect(() => {
    if (agreed) resumePendingTransfer().catch(() => {});
  }, [agreed]);

  // Hlášení chyb až po souhlasu.
  useEffect(() => {
    if (agreed) initSentry();
  }, [agreed]);

  return (
    <View style={{ flex: 1, backgroundColor: c.bg }}>
      <StatusBar style={scheme === 'dark' ? 'light' : 'dark'} />
      <Stack screenOptions={{ headerShown: false, contentStyle: { backgroundColor: c.bg } }}>
        <Stack.Protected guard={agreed}>
          <Stack.Screen name="(tabs)" />
          <Stack.Screen name="nastaveni" />
          <Stack.Screen name="prenos" />
          <Stack.Screen name="kniha/[id]" />
          <Stack.Screen name="akce/[id]" />
        </Stack.Protected>
        <Stack.Protected guard={!agreed}>
          <Stack.Screen name="consent" />
        </Stack.Protected>
      </Stack>
      <DialogHost />
    </View>
  );
}

function RootLayout() {
  const [fontsLoaded, fontError] = useFonts({
    Bricolage: require('../../assets/fonts/Bricolage.ttf'),
    BricolageBold: require('../../assets/fonts/BricolageBold.ttf'),
    Merriweather: require('../../assets/fonts/MerriweatherLight.ttf'),
    MerriweatherItalic: require('../../assets/fonts/MerriweatherLightItalic.ttf'),
    MerriweatherBold: require('../../assets/fonts/MerriweatherBold.ttf'),
  });
  // Lokální stav (souhlas, tutoriály, poslední tab, deník) musí být načtený před prvním vykreslením.
  const hydrated = useHydrated(useAppStore, useDenikStore, useSeznamkaStore);
  const ready = (fontsLoaded || !!fontError) && hydrated;

  useEffect(() => {
    if (ready) SplashScreen.hideAsync().catch(() => {});
  }, [ready]);

  if (!ready) return null;

  return (
    <GestureHandlerRootView style={{ flex: 1 }}>
      <SafeAreaProvider>
        <PersistQueryClientProvider
          client={queryClient}
          persistOptions={{
            persister: queryPersister,
            maxAge: PERSIST_MAX_AGE,
            dehydrateOptions: {
              shouldDehydrateQuery: (q) => q.state.status === 'success' && q.meta?.persist !== false,
            },
          }}
        >
          <RootStack />
        </PersistQueryClientProvider>
      </SafeAreaProvider>
    </GestureHandlerRootView>
  );
}

export default Sentry.wrap(RootLayout);
