import { Linking } from 'react-native';
import * as WebBrowser from 'expo-web-browser';

/** Otevře https odkaz v in-app prohlížeči (fallback systémový prohlížeč). Jiná schémata ignoruje. */
export async function openUrl(url: string | null | undefined): Promise<void> {
  if (!url || !/^https:\/\//i.test(url.trim())) return;
  try {
    await WebBrowser.openBrowserAsync(url.trim());
  } catch {
    await Linking.openURL(url.trim()).catch(() => {});
  }
}
