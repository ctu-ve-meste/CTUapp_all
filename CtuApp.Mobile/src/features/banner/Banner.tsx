import { Linking, Pressable, View } from 'react-native';
import { useQuery } from '@tanstack/react-query';
import { endpoints } from '@/api/endpoints';
import { Icon } from '@/components/Icon';
import { T } from '@/components/Text';
import { useAppStore } from '@/state/app';
import { fixed, radius } from '@/theme/tokens';
import { t } from '@/i18n/cs';
import { safeBannerUrl, visibleBanner } from './logic';

/** Volitelný banner z backendu. Bez nastaveného banneru, při chybě nebo offline se nezobrazí nic. */
export function Banner() {
  const dismissedId = useAppStore((s) => s.dismissedBannerId);
  const dismiss = useAppStore((s) => s.dismissBanner);
  const { data } = useQuery({
    queryKey: ['banner'],
    queryFn: async () => (await endpoints.banner()) ?? null,
    staleTime: 10 * 60 * 1000,
    retry: false,
  });
  const banner = visibleBanner(data, dismissedId);
  if (!banner) return null;
  const url = safeBannerUrl(banner.url);

  return (
    <View
      style={{
        flexDirection: 'row',
        alignItems: 'center',
        gap: 10,
        padding: 12,
        marginBottom: 12,
        borderRadius: radius.card,
        backgroundColor: fixed.accent,
      }}
    >
      <Pressable
        style={{ flex: 1 }}
        disabled={!url}
        accessibilityRole={url ? 'link' : 'text'}
        accessibilityHint={url ? t.banner.open : undefined}
        onPress={() => {
          if (url) Linking.openURL(url).catch(() => {});
        }}
      >
        <T variant="small" color="#000000">
          {banner.text}
        </T>
      </Pressable>
      <Pressable accessibilityRole="button" accessibilityLabel={t.banner.close} hitSlop={10} onPress={() => dismiss(banner.id)}>
        <Icon name="close" color="#000000" size={18} />
      </Pressable>
    </View>
  );
}
