import { safeBannerUrl, visibleBanner } from '@/features/banner/logic';

const b = { id: 'a1', text: 'Ahoj', url: null, od: null, do: null };

describe('banner', () => {
  it('bez banneru se nic neukáže', () => {
    expect(visibleBanner(undefined, null)).toBeNull();
    expect(visibleBanner(null, null)).toBeNull();
  });
  it('prázdný text se neukáže', () => {
    expect(visibleBanner({ ...b, text: '   ' }, null)).toBeNull();
  });
  it('zavřený banner zůstane skrytý, nový (jiné id) se ukáže', () => {
    expect(visibleBanner(b, 'a1')).toBeNull();
    expect(visibleBanner({ ...b, id: 'a2' }, 'a1')).not.toBeNull();
  });
  it('odkaz jen přes http(s)', () => {
    expect(safeBannerUrl('https://ctuvemeste.cz')).toBe('https://ctuvemeste.cz');
    expect(safeBannerUrl('javascript:alert(1)')).toBeNull();
    expect(safeBannerUrl(null)).toBeNull();
  });
});
