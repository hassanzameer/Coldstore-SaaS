import { Redirect } from 'expo-router'
import { useState } from 'react'
import { ActivityIndicator, KeyboardAvoidingView, Platform, Pressable, StyleSheet, View } from 'react-native'
import { Text, TextInput } from '../components/Text'
import { useTheme } from '../components/theme'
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

  const input = [styles.input, { borderColor: t.border, color: t.text, backgroundColor: t.surface }]
  return (
    <KeyboardAvoidingView style={[styles.screen, { backgroundColor: t.bg }]} behavior={Platform.OS === 'ios' ? 'padding' : undefined}>
      <View style={[styles.card, { backgroundColor: t.surface, borderColor: t.border }]}>
        <Text style={[styles.brand, { color: t.primary }]}>❄ ColdStore</Text>
        <LanguageSwitch />
        <Text style={[styles.title, { color: t.text }]}>{tr('Sign in')}</Text>
        <Text style={[styles.label, { color: t.text }]}>{tr('Email')}</Text>
        <TextInput
          accessibilityLabel="Email"
          style={input}
          autoCapitalize="none"
          autoComplete="email"
          keyboardType="email-address"
          value={email}
          onChangeText={setEmail}
        />
        <Text style={[styles.label, { color: t.text }]}>{tr('Password')}</Text>
        <TextInput accessibilityLabel="Password" style={input} secureTextEntry value={password} onChangeText={setPassword} onSubmitEditing={submit} />
        {error && (
          <Text accessibilityRole="alert" style={[styles.error, { color: t.danger }]}>
            {error}
          </Text>
        )}
        <Pressable
          accessibilityRole="button"
          disabled={busy || !email || !password}
          onPress={submit}
          style={[styles.button, { backgroundColor: t.primary, opacity: busy || !email || !password ? 0.6 : 1 }]}
        >
          {busy ? <ActivityIndicator color={t.onPrimary} /> : <Text style={[styles.buttonText, { color: t.onPrimary }]}>{tr('Sign in')}</Text>}
        </Pressable>
      </View>
    </KeyboardAvoidingView>
  )
}

const styles = StyleSheet.create({
  screen: { flex: 1, justifyContent: 'center', padding: 16 },
  card: { borderWidth: 1, borderRadius: 12, padding: 20, gap: 8 },
  brand: { fontWeight: '700', fontSize: 18 },
  title: { fontSize: 24, fontWeight: '700', marginBottom: 8 },
  label: { fontWeight: '500', marginTop: 4 },
  input: { borderWidth: 1, borderRadius: 8, paddingHorizontal: 12, paddingVertical: 12, fontSize: 16 },
  error: { marginTop: 4 },
  button: { marginTop: 12, borderRadius: 8, paddingVertical: 14, alignItems: 'center', minHeight: 48, justifyContent: 'center' },
  buttonText: { fontWeight: '600', fontSize: 16 },
})
