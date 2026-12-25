import { Redirect } from 'expo-router'
import { useState } from 'react'
import { KeyboardAvoidingView, Platform, ScrollView, StyleSheet, View } from 'react-native'
import { Icon } from '../components/Icon'
import { Picture } from '../components/Picture'
import { Text } from '../components/Text'
import { useTheme } from '../components/theme'
import { Button, IconInput, Notice } from '../components/ui'
import { ApiError } from '../lib/api'
import { useAuth } from '../lib/auth'
import { useI18n } from '../lib/i18n'
import { LanguageSwitch } from '../components/LanguageSwitch'

export default function LoginScreen() {
  const { user, login } = useAuth()
  const t = useTheme()
  const { tr } = useI18n()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  if (user) return <Redirect href="/" />

  async function submit() {
    setBusy(true)
    setError(null)
    try {
      await login(email.trim(), password)
    } catch (e) {
      setError(e instanceof ApiError ? e.message : tr('Cannot reach the server. Check your internet connection.'))
    } finally {
      setBusy(false)
    }
  }

  return (
    <KeyboardAvoidingView style={{ flex: 1, backgroundColor: t.bg }} behavior={Platform.OS === 'ios' ? 'padding' : undefined}>
      <ScrollView contentContainerStyle={styles.screen} keyboardShouldPersistTaps="handled">
        <View style={[styles.card, { backgroundColor: t.surface, borderColor: t.border }]}>
          <View style={styles.scene}><Picture name="cold-store" width="100%" height="100%" /></View>
          <View style={styles.form}>
            <View style={styles.top}>
              <View style={styles.brandRow}>
                <Icon name="snowflake" size={22} color={t.primary} />
                <Text style={[styles.brand, { color: t.primary }]}>ColdStore</Text>
              </View>
              <LanguageSwitch />
            </View>
            <Text style={[styles.title, { color: t.text }]}>{tr('Sign in')}</Text>
            <Text style={[styles.label, { color: t.text }]}>{tr('Email')}</Text>
            <IconInput icon="mail" accessibilityLabel="Email" autoCapitalize="none" autoComplete="email" keyboardType="email-address" value={email} onChangeText={setEmail} />
            <Text style={[styles.label, { color: t.text }]}>{tr('Password')}</Text>
            <IconInput icon="lock" accessibilityLabel="Password" secureTextEntry value={password} onChangeText={setPassword} onSubmitEditing={submit} />
            {error && <View accessibilityRole="alert"><Notice>{error}</Notice></View>}
            <View style={{ marginTop: 12 }}>
              <Button title={tr('Sign in')} busy={busy} onPress={submit} disabled={busy || !email || !password} />
            </View>
          </View>
        </View>
      </ScrollView>
    </KeyboardAvoidingView>
  )
}

const styles = StyleSheet.create({
  screen: { flexGrow: 1, justifyContent: 'center', padding: 16 },
  card: { borderWidth: 1, borderRadius: 16, overflow: 'hidden' },
  scene: { width: '100%', aspectRatio: 360 / 190 },
  form: { padding: 20, gap: 8 },
  top: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between' },
  brandRow: { flexDirection: 'row', alignItems: 'center', gap: 6 },
  brand: { fontWeight: '700', fontSize: 18 },
  title: { fontSize: 24, fontWeight: '700', marginVertical: 4 },
  label: { fontWeight: '500', marginTop: 4 },
})
