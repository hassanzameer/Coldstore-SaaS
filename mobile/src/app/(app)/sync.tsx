import { Stack } from 'expo-router'
import { Alert, FlatList, Pressable, StyleSheet, View } from 'react-native'
import { Text } from '../../components/Text'
import { useTheme } from '../../components/theme'
import { Icon } from '../../components/Icon'
import { Button, Card, Empty } from '../../components/ui'
import { useAuth } from '../../lib/auth'
import { useI18n } from '../../lib/i18n'
import { useSync } from '../../sync/SyncProvider'

const time = (iso: string) => new Date(iso).toLocaleString('en-PK', { timeZone: 'Asia/Karachi', dateStyle: 'medium', timeStyle: 'short' })

type QueuedRow = { kind: 'pending' | 'conflict'; id: string; label: string; createdAt: string; error?: string; attempts: number }
type Row = QueuedRow | { kind: 'synced'; id: string; label: string; createdAt: string; syncedAt: string; serverNumber?: string }

/**
 * Every entry made on this phone and where it stands:
 * waiting (saved here only), not accepted (needs action), or synced (posted, with the server's number).
 */
export default function SyncScreen() {
  const t = useTheme()
  const { tr } = useI18n()
  const { logout } = useAuth()
  const { items, synced, online, syncing, needsSignIn, flush, discard, retry } = useSync()
  const rows: Row[] = [
    ...items.filter((i) => i.status === 'conflict').map((i) => ({ kind: 'conflict' as const, id: i.id, label: i.label, createdAt: i.createdAt, error: i.error, attempts: i.attempts })),
    ...items.filter((i) => i.status === 'pending').map((i) => ({ kind: 'pending' as const, id: i.id, label: i.label, createdAt: i.createdAt, attempts: i.attempts })),
    ...synced.map((s) => ({ kind: 'synced' as const, ...s })),
  ]
  const badge = { pending: ['#fff7e0', '#6b4e00', tr('Waiting to sync'), 'clock'], conflict: ['#fdecea', '#8a1c12', tr('Not accepted'), 'alert'], synced: ['#e6f4ea', '#1e6b34', tr('Synced'), 'check'] } as const

  function review(r: QueuedRow) {
    Alert.alert(tr('Not accepted'), `${r.label}\n\n${r.error ?? ''}\n\n${tr('Fix the problem (for example dues or stock), then send again, or discard this entry and enter it fresh.')}`, [
      { text: tr('Keep for now') },
      { text: tr('Send again'), onPress: () => retry(r.id) },
      { text: tr('Discard'), style: 'destructive', onPress: () => discard(r.id) },
    ])
  }

  return (
    <View style={{ flex: 1, backgroundColor: t.bg }}>
      <Stack.Screen options={{ title: tr('Sync') }} />
      <FlatList
        data={rows}
        keyExtractor={(r) => `${r.kind}:${r.id}`}
        contentContainerStyle={{ padding: 16, gap: 10 }}
        ListHeaderComponent={
          <View style={{ gap: 8, marginBottom: 6 }}>
            <View style={styles.status}>
              <Icon name={online ? 'check' : 'cloudOff'} color={online ? '#17803d' : t.muted} />
              <Text style={{ color: t.text, flexShrink: 1 }}>{online ? tr('Online') : tr('Offline: entries are saved on this phone')}</Text>
            </View>
            {needsSignIn && (
              <Card>
                <Text style={{ color: '#8a1c12', fontWeight: '600' }}>{tr('Your session has ended. Sign in again; waiting entries are kept and will be sent.')}</Text>
                <Button icon="lock" title={tr('Sign in again')} onPress={logout} />
              </Card>
            )}
            <Button icon="sync" title={syncing ? tr('Sending…') : tr('Send now')} onPress={flush} disabled={syncing || !online} kind="secondary" />
          </View>
        }
        ListEmptyComponent={<Empty picture="phone-sync" text={tr('Nothing entered on this phone yet.')} />}
        renderItem={({ item: r }) => (
          <Pressable disabled={r.kind !== 'conflict'} onPress={() => r.kind === 'conflict' && review(r)} accessibilityRole={r.kind === 'conflict' ? 'button' : undefined}>
            <Card>
              <View style={styles.row}>
                <View style={[styles.badge, { backgroundColor: badge[r.kind][0] }]}>
                  <Icon name={badge[r.kind][3]} size={14} color={badge[r.kind][1]} />
                  <Text style={{ color: badge[r.kind][1], fontSize: 12, fontWeight: '600' }}>{badge[r.kind][2]}</Text>
                </View>
                {r.kind === 'synced' && r.serverNumber && <Text style={{ color: t.text, fontWeight: '700' }}>{r.serverNumber}</Text>}
              </View>
              <Text style={{ color: t.text }}>{r.label}</Text>
              <Text style={{ color: t.muted, fontSize: 12 }}>
                {tr('Entered {t}', { t: time(r.createdAt) })}{r.kind === 'synced' ? ` · ${tr('Synced {t}', { t: time(r.syncedAt) })}` : ''}
              </Text>
              {r.kind === 'conflict' && <Text style={{ color: '#8a1c12' }}>{r.error}</Text>}
            </Card>
          </Pressable>
        )}
      />
    </View>
  )
}

const styles = StyleSheet.create({
  row: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between', gap: 8 },
  badge: { flexDirection: 'row', alignItems: 'center', gap: 4, paddingHorizontal: 8, paddingVertical: 3, borderRadius: 12 },
  status: { flexDirection: 'row', alignItems: 'center', gap: 8 },
})
