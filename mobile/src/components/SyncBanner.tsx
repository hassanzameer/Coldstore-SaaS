import { router } from 'expo-router'
import { Pressable } from 'react-native'
import { Icon } from './Icon'
import { Text } from './Text'
import { useSync } from '../sync/SyncProvider'
import { useTheme } from './theme'
import { useI18n } from '../lib/i18n'

/**
 * Shows offline state, entries waiting on this phone, entries the server did not accept and an expired session.
 * Tapping opens the sync screen. Nothing here is a posted gate pass until the server returns its number.
 */
export function SyncBanner() {
  const { items, online, syncing, needsSignIn } = useSync()
  const t = useTheme()
  const { tr } = useI18n()
  const pending = items.filter((i) => i.status === 'pending').length
  const conflicts = items.filter((i) => i.status === 'conflict').length
  if (online && pending === 0 && conflicts === 0 && !needsSignIn) return null

  const text = [
    !online && tr('Offline: entries are saved on this phone'),
    pending > 0 && tr('{n} saved on this phone, waiting to sync', { n: pending }) + (syncing ? '…' : ''),
    needsSignIn && tr('Sign in again to send them'),
    conflicts > 0 && tr('{n} not accepted, tap to review', { n: conflicts }),
  ].filter(Boolean).join(' · ')
  const bad = conflicts > 0 || needsSignIn

  return (
    <Pressable accessibilityRole="button" onPress={() => router.push('/sync')}
      style={{ backgroundColor: bad ? '#fdecea' : '#fff7e0', flexDirection: 'row', alignItems: 'center', gap: 8, padding: 12, borderBottomWidth: 1, borderColor: t.border }}>
      <Icon name={bad ? 'alert' : online ? 'clock' : 'cloudOff'} color={bad ? '#8a1c12' : '#6b4e00'} />
      <Text style={{ color: bad ? '#8a1c12' : '#6b4e00', flexShrink: 1, fontWeight: '500' }}>{text}</Text>
    </Pressable>
  )
}
