import { Stack } from 'expo-router'
import { StatusBar } from 'expo-status-bar'
import { SafeAreaProvider } from 'react-native-safe-area-context'
import { AuthProvider } from '../lib/auth'
import { I18nProvider } from '../lib/i18n'
import { SyncProvider } from '../sync/SyncProvider'

export default function RootLayout() {
  return (
    <SafeAreaProvider>
      <I18nProvider>
        <AuthProvider>
          <SyncProvider>
            <StatusBar style="auto" />
            <Stack screenOptions={{ headerShown: false }} />
          </SyncProvider>
        </AuthProvider>
      </I18nProvider>
    </SafeAreaProvider>
  )
}
