import { Pressable, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import type { BottomTabBarProps } from 'expo-router/js-tabs';
import { fixed, fonts } from '@/theme/tokens';
import { useTheme } from '@/theme/theme';
import { t } from '@/i18n/cs';
import { T } from './Text';
import { Icon, type IconName } from './Icon';

const TABS: Record<string, { label: string; icon: IconName }> = {
  index: { label: t.tabs.denik, icon: 'diary' },
  policka: { label: t.tabs.policka, icon: 'shelf' },
  seznamka: { label: t.tabs.seznamka, icon: 'heart' },
  akce: { label: t.tabs.akce, icon: 'pin' },
};

/** Spodní lišta podle redesignu: 4 sloupce, aktivní tab = žlutá pilulka s ikonou. */
export function BottomTabBar({ state, emitter, navigateToTab }: BottomTabBarProps) {
  const { c } = useTheme();
  const insets = useSafeAreaInsets();
  return (
    <View
      accessibilityRole="tablist"
      style={{
        flexDirection: 'row',
        borderTopWidth: 1,
        borderTopColor: c.line,
        backgroundColor: c.bg,
        paddingBottom: insets.bottom,
      }}
    >
      {state.routes.map((route, index) => {
        const tab = TABS[route.name];
        if (!tab) return null;
        const focused = state.index === index;
        return (
          <Pressable
            key={route.key}
            accessibilityRole="tab"
            accessibilityState={{ selected: focused }}
            accessibilityLabel={tab.label}
            onPress={() => {
              const event = emitter.emit({ type: 'tabPress', target: route.key, canPreventDefault: true });
              if (!focused && !event.defaultPrevented) navigateToTab(route.key);
            }}
            style={{ flex: 1, alignItems: 'center', paddingVertical: 8, gap: 4, minHeight: 64 }}
          >
            {/* Pilulka má vždy neprůhlednou barvu (neaktivní = barva lišty): na Androidu se při přepnutí
                z 'transparent' vytvořilo pozadí bez zaoblení a z pilulky byl po návratu na tab obdélník. */}
            <View
              style={{
                width: 64,
                height: 32,
                borderRadius: 16,
                overflow: 'hidden',
                alignItems: 'center',
                justifyContent: 'center',
                backgroundColor: focused ? fixed.accent : c.bg,
              }}
            >
              <Icon name={tab.icon} color={focused ? fixed.onAccent : c.inkMuted} size={22} />
            </View>
            <T maxFontSizeMultiplier={1.3} numberOfLines={1} style={{ fontFamily: fonts.head, fontSize: 13, lineHeight: 17, color: focused ? c.ink : c.inkMuted }}>
              {tab.label}
            </T>
          </Pressable>
        );
      })}
    </View>
  );
}
