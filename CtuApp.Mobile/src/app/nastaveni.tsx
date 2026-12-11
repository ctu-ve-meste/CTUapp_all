import { useEffect, useState } from 'react';
import { Linking, Platform, ScrollView, View } from 'react-native';
import * as Application from 'expo-application';
import * as Clipboard from 'expo-clipboard';
import * as MailComposer from 'expo-mail-composer';
import { endpoints } from '@/api/endpoints';
import { getDeviceId, getTokenExpiry } from '@/api/client';
import { useDenikStore } from '@/features/denik/store';
import { Button, Chip, IconButton } from '@/components/Button';
import { AppHeader, Card, Divider, ListRow, SectionHeading, Spines } from '@/components/Layout';
import { Screen } from '@/components/Screen';
import { T } from '@/components/Text';
import { config } from '@/config';
import { confirm, showMessage, toast } from '@/lib/dialog';
import { openUrl } from '@/lib/links';
import { resetApp } from '@/lib/resetApp';
import { useAppStore, type ThemePref } from '@/state/app';
import { useTheme } from '@/theme/theme';
import { space, spinesSuffix } from '@/theme/tokens';
import { t } from '@/i18n/cs';

const THEMES: { id: ThemePref; label: string }[] = [
  { id: 'auto', label: t.nastaveni.themeAuto },
  { id: 'light', label: t.nastaveni.themeLight },
  { id: 'dark', label: t.nastaveni.themeDark },
];

function osText() {
  return `${Platform.OS === 'android' ? 'Android' : Platform.OS} ${String(Platform.Version)}`;
}

export default function Nastaveni() {
  const { c } = useTheme();
  const themePref = useAppStore((s) => s.themePref);
  const setThemePref = useAppStore((s) => s.setThemePref);
  const resetTutorials = useAppStore((s) => s.resetTutorials);
  const demoCoDnes = useAppStore((s) => s.demoCoDnes);
  const setDemoCoDnes = useAppStore((s) => s.setDemoCoDnes);
  const [deviceId, setDeviceId] = useState<string | null>(null);
  const [showId, setShowId] = useState(false);
  const [deleting, setDeleting] = useState(false);

  useEffect(() => {
    getDeviceId().then(setDeviceId);
  }, []);

  const masked = deviceId ? (showId ? deviceId : `••••••••-${deviceId.slice(-4)}`) : t.nastaveni.deviceIdUnknown;

  const copyId = async () => {
    if (!deviceId) return;
    await Clipboard.setStringAsync(deviceId);
    toast(t.common.copied, 'copy');
  };

  // Do e-mailu jen Device ID, verze, systém, platnost přihlášení a poslední sync – nikdy JWT (F2, BUGS 16).
  const contactSupport = async () => {
    const fmt = (d: Date) => d.toLocaleString('cs-CZ');
    const exp = await getTokenExpiry();
    const lastSyncAt = useDenikStore.getState().lastSyncAt;
    const body = t.nastaveni.supportBody({
      deviceId: deviceId ?? '-',
      version: `${config.appVersion} (${Application.nativeBuildVersion ?? '?'})`,
      os: osText(),
      login: !exp ? t.nastaveni.loginNone : exp.getTime() > Date.now() ? t.nastaveni.loginValidUntil(fmt(exp)) : t.nastaveni.loginExpired,
      lastSync: lastSyncAt ? fmt(new Date(lastSyncAt)) : t.nastaveni.never,
    });
    try {
      if (await MailComposer.isAvailableAsync()) {
        await MailComposer.composeAsync({ recipients: [config.supportEmail], subject: t.nastaveni.supportSubject, body });
        return;
      }
      const url = `mailto:${config.supportEmail}?subject=${encodeURIComponent(t.nastaveni.supportSubject)}&body=${encodeURIComponent(body)}`;
      if (await Linking.canOpenURL(url)) {
        await Linking.openURL(url);
        return;
      }
    } catch {
      // fallback níže
    }
    await Clipboard.setStringAsync(config.supportEmail);
    showMessage(t.nastaveni.support, t.nastaveni.noMailApp, 'mail');
  };

  const deleteData = async () => {
    const ok = await confirm({ title: t.nastaveni.deleteTitle, message: t.nastaveni.deleteText, confirmLabel: t.nastaveni.deleteConfirm, destructive: true, icon: 'trash' });
    if (!ok) return;
    setDeleting(true);
    try {
      await endpoints.deleteData();
    } catch {
      setDeleting(false);
      showMessage(t.common.error, t.nastaveni.deleteError);
      return;
    }
    toast(t.nastaveni.deleted, 'trash');
    await resetApp(); // → obrazovka souhlasu (F5)
  };

  return (
    <Screen>
      <AppHeader back hideSettings />
      <ScrollView contentContainerStyle={{ paddingHorizontal: space.gutter, paddingBottom: 40, gap: 24 }}>
        <SectionHeading kicker={t.nastaveni.kicker} title={t.nastaveni.title} />

        <View style={{ gap: 10 }}>
          <T variant="kicker">{t.nastaveni.appearance}</T>
          <Card style={{ gap: 12 }}>
            <T variant="h4">{t.nastaveni.theme}</T>
            <View style={{ flexDirection: 'row', gap: 8, flexWrap: 'wrap' }}>
              {THEMES.map((th) => (
                <Chip key={th.id} label={th.label} selected={themePref === th.id} onPress={() => setThemePref(th.id)} surface={c.card} />
              ))}
            </View>
          </Card>
        </View>

        <View style={{ gap: 10 }}>
          <T variant="kicker">{t.nastaveni.info}</T>
          <Card flush>
            <ListRow icon="shield" title={t.nastaveni.privacy} trailingIcon="external" onPress={() => openUrl(config.privacyUrl)} />
            <Divider inset={54} />
            <ListRow icon="document" title={t.nastaveni.tos} trailingIcon="external" onPress={() => openUrl(config.tosUrl)} />
            <Divider inset={54} />
            <ListRow
              icon="refresh"
              title={t.nastaveni.tutorialAgain}
              onPress={() => {
                resetTutorials();
                toast(t.nastaveni.tutorialAgainDone, 'check');
              }}
            />
            <Divider inset={54} />
            <ListRow icon="mail" title={t.nastaveni.support} subtitle={config.supportEmail} onPress={contactSupport} />
          </Card>
        </View>

        {config.appVariant !== 'production' ? (
          <View style={{ gap: 10 }}>
            <T variant="kicker">Test</T>
            <Card>
              <Chip label={t.nastaveni.demoCoDnes} selected={demoCoDnes} onPress={() => setDemoCoDnes(!demoCoDnes)} surface={c.card} />
            </Card>
          </View>
        ) : null}

        <View style={{ gap: 10 }}>
          <T variant="kicker">{t.nastaveni.diagnostics}</T>
          <Card style={{ gap: 8 }}>
            <T variant="h4">{t.nastaveni.deviceId}</T>
            <View style={{ flexDirection: 'row', alignItems: 'center', gap: 4 }}>
              <T variant="small" color={c.inkMuted} style={{ flex: 1 }} selectable={showId} numberOfLines={2}>
                {masked}
              </T>
              {deviceId ? (
                <>
                  <IconButton icon="eye" label={showId ? t.nastaveni.hide : t.nastaveni.show} onPress={() => setShowId((v) => !v)} size={40} iconSize={20} />
                  <IconButton icon="copy" label={t.nastaveni.copy} onPress={copyId} size={40} iconSize={20} />
                </>
              ) : null}
            </View>
          </Card>
        </View>

        <View style={{ gap: 10 }}>
          <T variant="kicker">{t.nastaveni.myData}</T>
          <Card style={{ gap: 12 }}>
            <T variant="small" color={c.inkMuted}>
              {t.nastaveni.myDataText}
            </T>
            <Button variant="danger" icon="trash" label={t.nastaveni.deleteData} loading={deleting} onPress={deleteData} />
          </Card>
        </View>

        <View style={{ gap: 10 }}>
          <T variant="kicker">{t.nastaveni.sources}</T>
          <Card style={{ gap: 10 }}>
            {t.nastaveni.sourcesList.map(([name, what]) => (
              <View key={name}>
                <T variant="h4" style={{ fontSize: 15 }}>
                  {name}
                </T>
                <T variant="meta">{what}</T>
              </View>
            ))}
          </Card>
        </View>

        <View style={{ alignItems: 'center', gap: 6, marginTop: 8 }}>
          <Spines text={`${spinesSuffix}${spinesSuffix}`} size={22} />
          <T variant="meta" center>
            {t.nastaveni.motto}
          </T>
          <T variant="meta" center>
            {t.nastaveni.version(`${config.appVersion}${config.appVariant === 'development' ? ' (dev)' : ''}`)}
          </T>
        </View>
      </ScrollView>
    </Screen>
  );
}
