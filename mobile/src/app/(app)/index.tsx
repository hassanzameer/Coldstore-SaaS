import { router, Stack } from 'expo-router'
import { useCallback, useEffect, useState } from 'react'
import { FlatList, Pressable, RefreshControl, StyleSheet, View } from 'react-native'
import { Icon } from '../../components/Icon'
import { Picture } from '../../components/Picture'
import type { PictureName } from '../../components/pictures'
import { Text } from '../../components/Text'
import { SyncBanner } from '../../components/SyncBanner'
import { useTheme } from '../../components/theme'
import { Bar, Card, IconBadge, Notice } from '../../components/ui'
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
          headerTitleStyle: { fontSize: 17 }, // room for a full store name beside Sign out
          headerRight: () => (
            <Pressable accessibilityRole="button" onPress={logout} hitSlop={12} style={styles.iconText}>
              <Icon name="logout" size={18} color={t.primary} />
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
            <LanguageSwitch />
            <View style={[styles.hero, { backgroundColor: t.surface, borderColor: t.border }]}>
              <View style={styles.scene}><Picture name="cold-store" width="100%" height="100%" /></View>
              {data && (
                <View style={styles.totals}>
                  <Total icon="inventory" label={tr('Bags in store')} value={fmt.format(data.reduce((n, f) => n + f.occupiedBags, 0))} color={t.violet} background={t.violetSoft} />
                  <Total icon="snowflake" label={tr('Free space (bags)')} value={fmt.format(data.reduce((n, f) => n + Math.max(f.capacityBags - f.occupiedBags, 0), 0))} color={t.teal} background={t.tealSoft} />
                </View>
              )}
            </View>
            <View style={styles.actions}>
              <Tile picture="truck-in" title={tr('New inward')} color={t.blue} background={t.blueSoft} onPress={() => router.push('/inward')} />
              <Tile picture="truck-out" title={tr('New outward')} color={t.orange} background={t.orangeSoft} onPress={() => router.push('/outward')} />
              <Tile picture="farmers" title={tr('Customers')} color={t.violet} background={t.violetSoft} onPress={() => router.push('/customers')} />
              <Tile picture="phone-sync" title={tr('Sync')} color={t.teal} background={t.tealSoft} onPress={() => router.push('/sync')} />
            </View>
            <Text style={[styles.h1, { color: t.text }]}>{tr('Occupancy')}</Text>
            {stale && <Text style={{ color: t.muted }}>{tr('Showing saved data; pull to refresh when online.')}</Text>}
            {error && <Notice>{tr(error)}</Notice>}
          </View>
        }
        renderItem={({ item: f }) => (
          <Card>
            <View style={styles.rowBetween}>
              <IconBadge name="facilities" size={36} color={t.blue} background={t.blueSoft} />
              <Text style={[styles.name, { color: t.text }]}>{f.name}</Text>
              <Text style={{ color: t.text, fontWeight: '600' }}>{pct(f.percent)}</Text>
            </View>
            <Text style={{ color: t.muted }}>{tr('{a} of {b} bags', { a: fmt.format(f.occupiedBags), b: fmt.format(f.capacityBags) })}</Text>
            <Bar percent={f.percent} />
            {f.chambers.map((c) => (
              <View key={c.chamberId} style={styles.chamber}>
                <Icon name="snowflake" size={16} color={t.teal} />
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

/** Big picture button, so the gate jobs are found by their drawing as well as their name. */
function Tile({ picture, title, color, background, onPress }: { picture: PictureName; title: string; color: string; background: string; onPress: () => void }) {
  return (
    <Pressable accessibilityRole="button" onPress={onPress} style={({ pressed }) => [styles.tile, { backgroundColor: background, opacity: pressed ? 0.7 : 1 }]}>
      <Picture name={picture} width={104} height={80} />
      <Text style={[styles.tileText, { color }]}>{title}</Text>
    </Pressable>
  )
}

function Total({ icon, label, value, color, background }: { icon: 'inventory' | 'snowflake'; label: string; value: string; color: string; background: string }) {
  const t = useTheme()
  return (
    <View style={styles.total}>
      <IconBadge name={icon} color={color} background={background} />
      <View style={{ flex: 1 }}>
        <Text style={{ color: t.text, fontSize: 19, fontWeight: '700' }}>{value}</Text>
        <Text style={{ color: t.muted, fontSize: 13 }}>{label}</Text>
      </View>
    </View>
  )
}

const styles = StyleSheet.create({
  actions: { flexDirection: 'row', flexWrap: 'wrap', gap: 12 },
  tile: { flexGrow: 1, flexBasis: '45%', alignItems: 'center', gap: 6, borderRadius: 16, paddingVertical: 14, paddingHorizontal: 8 },
  tileText: { fontSize: 17, fontWeight: '700', textAlign: 'center' },
  hero: { borderWidth: 1, borderRadius: 16, overflow: 'hidden' },
  scene: { width: '100%', aspectRatio: 360 / 168 },
  totals: { flexDirection: 'row', gap: 12, padding: 14 },
  total: { flex: 1, flexDirection: 'row', alignItems: 'center', gap: 10 },
  iconText: { flexDirection: 'row', alignItems: 'center', gap: 6 },
  h1: { fontSize: 22, fontWeight: '700' },
  name: { flex: 1, fontSize: 17, fontWeight: '600' },
  rowBetween: { flexDirection: 'row', alignItems: 'center', gap: 10 },
  chamber: { flexDirection: 'row', alignItems: 'center', gap: 10, marginTop: 6 },
  code: { width: 36, fontWeight: '600' },
  bags: { width: 64, textAlign: 'right', fontVariant: ['tabular-nums'] },
})
