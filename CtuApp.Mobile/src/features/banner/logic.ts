import type { BannerDto } from '@/api/types';

/** Banner se ukáže, jen když existuje, není prázdný a uživatel právě tenhle (podle id) nezavřel. */
export function visibleBanner(banner: BannerDto | undefined | null, dismissedId: string | null): BannerDto | null {
  if (!banner || !banner.id || !banner.text?.trim()) return null;
  return banner.id === dismissedId ? null : banner;
}

/** Odkaz banneru otevíráme jen přes http(s). */
export function safeBannerUrl(url: string | null | undefined): string | null {
  return url && /^https?:\/\//i.test(url) ? url : null;
}
