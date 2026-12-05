import { router } from 'expo-router';
import { pushOnce, resetNavigationLock } from '@/lib/navigation';

jest.mock('expo-router', () => ({ router: { push: jest.fn() } }));

describe('pushOnce', () => {
  beforeEach(() => {
    resetNavigationLock();
    (router.push as jest.Mock).mockClear();
  });
  it('dvojí klepnutí do 700 ms otevře obrazovku jen jednou', () => {
    let t = 1000;
    expect(pushOnce('/nastaveni', () => t)).toBe(true);
    t += 300;
    expect(pushOnce('/nastaveni', () => t)).toBe(false);
    t += 500;
    expect(pushOnce('/nastaveni', () => t)).toBe(true);
    expect(router.push).toHaveBeenCalledTimes(2);
  });
});
