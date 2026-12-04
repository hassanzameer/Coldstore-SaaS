import { Alert, Pressable, Text } from 'react-native'
import { useSync } from '../sync/SyncProvider'
import { useTheme } from './theme'
import { useI18n } from '../lib/i18n'

/** Shows offline state and entries waiting to sync; tap a conflict to review or discard it. */
export function SyncBanner() {
  const { items, online, syncing, flush, discard } = useSync()
  const t = useTheme()
  const { tr } = useI18n()
  const pending = items.filter((i) => i.status === 'pending').length
  const conflicts = items.filter((i) => i.status === 'conflict')
  if (online && pending === 0 && conflicts.length === 0) return null

  const text = [
    !online && tr('Offline: entries are saved on this phone'),
    pending > 0 && `${pending} waiting to sync${syncing ? '…' : ''}`,
    conflicts.length > 0 && `${conflicts.length} not accepted, tap to review`,
  ].filter(Boolean).join(' · ')

  function review() {
    const c = conflicts[0]
    if (!c) return flush()
    Alert.alert('Entry not accepted', `${c.label}\n\n${c.error ?? ''}\n\nCorrect it and enter it again, then discard this copy.`, [
      { text: 'Keep for now' },
      { text: 'Discard', style: 'destructive', onPress: () => discard(c.id) },
    ])
  }

  return (
    <Pressable accessibilityRole="button" onPress={review}
      style={{ backgroundColor: conflicts.length ? '#fdecea' : '#fff7e0', padding: 12, borderBottomWidth: 1, borderColor: t.border }}>
      <Text style={{ color: conflicts.length ? '#8a1c12' : '#6b4e00', fontWeight: '500' }}>{text}</Text>
    </Pressable>
  )
}
