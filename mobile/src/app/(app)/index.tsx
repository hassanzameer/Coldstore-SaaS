import { router, Stack } from 'expo-router'
import { useCallback, useEffect, useState } from 'react'
import { FlatList, Pressable, RefreshControl, StyleSheet, View } from 'react-native'
import { Text } from '../../components/Text'
import { SyncBanner } from '../../components/SyncBanner'
import { useTheme } from '../../components/theme'
import { Bar, Button, Card } from '../../components/ui'
import { useAuth } from '../../lib/auth'
import { cachedGet } from '../../lib/cache'
import type { FacilityOccupancy } from '../../lib/types'
import { useSync } from '../../sync/SyncProvider'
import { useI18n } from '../../lib/i18n'
import { LanguageSwitch } from '../../components/LanguageSwitch'

const fmt = new Intl.NumberFormat('en-PK')
const pct = (p: number | null) => (p == null ? '—' : `${p.toFixed(1)}%`)

/** Dashboard: chamber occupancy per facility (cached for offline viewing). */
export default function DashboardScreen() {
  const { user, logout } = useAuth()
  const { items } = useSync()
  const t = useTheme()
  const { tr } = useI18n()
  const [data, setData] = useState<FacilityOccupancy[] | null>(null)
  const [stale, setStale] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [refreshing, setRefreshing] = useState(false)

  const load = useCallback(async () => {
    setRefreshing(true)
    try {
      const res = await cachedGet<FacilityOccupancy[]>('/api/occupancy')
      setData(res.data)
      setStale(res.stale)
      setError(null)
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Could not load occupancy')
    } finally {
      setRefreshing(false)
    }
  }, [])

  useEffect(() => {
    load()
  }, [load, items.length])

  return (
    <View style={{ flex: 1, backgroundColor: t.bg }}>
      <Stack.Screen
        options={{
          title: user?.tenantName ?? 'ColdStore',
          headerRight: () => (
            <Pressable accessibilityRole="button" onPress={logout} hitSlop={12}>
              <Text style={{ color: t.primary }}>{tr('Sign out')}</Text>
            </Pressable>
          ),
        }}
      />
      <SyncBanner />
      <FlatList
        data={data ?? []}
        keyExtractor={(f) => f.facilityId}
        refreshControl={<RefreshControl refreshing={refreshing} onRefresh={load} />}
        contentContainerStyle={{ padding: 16, gap: 12 }}
        ListHeaderComponent={
          <View style={{ gap: 12 }}>
            <View style={styles.actions}>
              <View style={{ flex: 1 }}><Button title={tr('New inward')} onPress={() => router.push('/inward')} /></View>
              <View style={{ flex: 1 }}><Button title={tr('New outward')} onPress={() => router.push('/outward')} /></View>
              <View style={{ flex: 1 }}><Button title={tr('Customers')} kind="secondary" onPress={() => router.push('/customers')} /></View>
            </View>
            <LanguageSwitch />
            <Text style={[styles.h1, { color: t.text }]}>{tr('Occupancy')}</Text>
            {stale && <Text style={{ color: t.muted }}>{tr('Showing saved data; pull to refresh when online.')}</Text>}
            {error && <Text style={{ color: t.danger }}>{tr(error)}</Text>}
          </View>
        }
        renderItem={({ item: f }) => (
          <Card>
            <View style={styles.rowBetween}>
              <Text style={[styles.name, { color: t.text }]}>{f.name}</Text>
              <Text style={{ color: t.text, fontWeight: '600' }}>{pct(f.percent)}</Text>
            </View>
            <Text style={{ color: t.muted }}>{tr('{a} of {b} bags', { a: fmt.format(f.occupiedBags), b: fmt.format(f.capacityBags) })}</Text>
            <Bar percent={f.percent} />
            {f.chambers.map((c) => (
              <View key={c.chamberId} style={styles.chamber}>
                <Text style={[styles.code, { color: t.text }]}>{c.code}</Text>
                <View style={{ flex: 1 }}><Bar percent={c.percent} /></View>
                <Text style={[styles.bags, { color: t.muted }]}>{fmt.format(c.occupiedBags)}</Text>
              </View>
            ))}
          </Card>
        )}
      />
    </View>
  )
}

const styles = StyleSheet.create({
  actions: { flexDirection: 'row', gap: 12 },
  h1: { fontSize: 22, fontWeight: '700' },
  name: { fontSize: 17, fontWeight: '600' },
  rowBetween: { flexDirection: 'row', justifyContent: 'space-between' },
  chamber: { flexDirection: 'row', alignItems: 'center', gap: 10, marginTop: 6 },
  code: { width: 36, fontWeight: '600' },
  bags: { width: 64, textAlign: 'right', fontVariant: ['tabular-nums'] },
})
