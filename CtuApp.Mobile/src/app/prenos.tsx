import { useState } from 'react';
import { ScrollView, TextInput, View } from 'react-native';
import * as Clipboard from 'expo-clipboard';
import { router } from 'expo-router';
import { endpoints } from '@/api/endpoints';
import { ApiError } from '@/api/client';
import { Button, IconButton } from '@/components/Button';
import { AppHeader, Card, SectionHeading } from '@/components/Layout';
import { Screen } from '@/components/Screen';
import { T } from '@/components/Text';
import { claimTransfer } from '@/features/transfer/claim';
import { formatTransferInput, normalizeTransferCode } from '@/features/transfer/code';
import { startPushRegistration } from '@/lib/push';
import { confirm, showMessage, toast } from '@/lib/dialog';
import { useTheme } from '@/theme/theme';
import { fonts, space } from '@/theme/tokens';
import { t } from '@/i18n/cs';

export default function Prenos() {
  const { c } = useTheme();
  const [code, setCode] = useState<{ code: string; expiresAt: Date } | null>(null);
  const [creating, setCreating] = useState(false);
  const [input, setInput] = useState('');
  const [claiming, setClaiming] = useState(false);

  const create = async () => {
    setCreating(true);
    try {
      const dto = await endpoints.createTransferCode();
      setCode({ code: dto.code, expiresAt: new Date(dto.expiresAt) });
    } catch {
      showMessage(t.common.error, t.prenos.createError);
    } finally {
      setCreating(false);
    }
  };

  const claim = async () => {
    if (!normalizeTransferCode(input)) {
      showMessage(t.common.error, t.prenos.invalidCode);
      return;
    }
    const ok = await confirm({ title: t.prenos.confirmTitle, message: t.prenos.confirmText, confirmLabel: t.prenos.confirmOk, destructive: true, icon: 'refresh' });
    if (!ok) return;
    setClaiming(true);
    try {
      await claimTransfer(input);
      toast(t.prenos.done, 'check');
      startPushRegistration().catch(() => {});
      router.replace('/');
    } catch (e) {
      const status = e instanceof ApiError ? e.status : 0;
      showMessage(t.common.error, status === 404 ? t.prenos.wrongCode : status === 429 ? t.prenos.tooMany : t.prenos.claimError);
    } finally {
      setClaiming(false);
    }
  };

  return (
    <Screen>
      <AppHeader back hideSettings />
      <ScrollView contentContainerStyle={{ paddingHorizontal: space.gutter, paddingBottom: 40, gap: 24 }} keyboardShouldPersistTaps="handled">
        <SectionHeading kicker={t.prenos.kicker} title={t.prenos.title} />
        <T variant="small" color={c.inkMuted}>
          {t.prenos.intro}
        </T>

        <Card style={{ gap: 12 }}>
          <T variant="h4">{t.prenos.fromTitle}</T>
          <T variant="small" color={c.inkMuted}>
            {t.prenos.fromText}
          </T>
          {code ? (
            <View style={{ gap: 6 }}>
              <T variant="kicker">{t.prenos.codeLabel}</T>
              <View style={{ flexDirection: 'row', alignItems: 'center', gap: 4 }}>
                <T variant="h2" style={{ flex: 1, letterSpacing: 2 }} selectable accessibilityLabel={code.code.split('').join(' ')}>
                  {code.code}
                </T>
                <IconButton
                  icon="copy"
                  label={t.nastaveni.copy}
                  size={40}
                  iconSize={20}
                  onPress={async () => {
                    await Clipboard.setStringAsync(code.code);
                    toast(t.common.copied, 'copy');
                  }}
                />
              </View>
              <T variant="meta">{t.prenos.validUntil(code.expiresAt.toLocaleTimeString('cs-CZ', { hour: '2-digit', minute: '2-digit' }))}</T>
            </View>
          ) : null}
          <Button label={t.prenos.createCode} loading={creating} onPress={create} />
        </Card>

        <Card style={{ gap: 12 }}>
          <T variant="h4">{t.prenos.toTitle}</T>
          <T variant="small" color={c.inkMuted}>
            {t.prenos.toText}
          </T>
          <TextInput
            value={input}
            onChangeText={(v) => setInput(formatTransferInput(v))}
            placeholder={t.prenos.inputPlaceholder}
            placeholderTextColor={c.inkMuted}
            autoCapitalize="characters"
            autoCorrect={false}
            maxLength={11}
            accessibilityLabel={t.prenos.toTitle}
            style={{
              fontFamily: fonts.body,
              fontSize: 20,
              letterSpacing: 2,
              color: c.ink,
              borderWidth: 1,
              borderColor: c.line,
              borderRadius: 12,
              paddingHorizontal: 14,
              paddingVertical: 12,
            }}
          />
          <Button label={t.prenos.claim} loading={claiming} disabled={!normalizeTransferCode(input)} onPress={claim} />
        </Card>
      </ScrollView>
    </Screen>
  );
}
