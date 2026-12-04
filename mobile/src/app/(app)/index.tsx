import { Stack } from 'expo-router'
import { useCallback, useEffect, useState } from 'react'
import { FlatList, Pressable, RefreshControl, StyleSheet, Text, View } from 'react-native'
import { useTheme } from '../../components/theme'
import { api } from '../../lib/api'
import { useAuth } from '../../lib/auth'
import type { Facility } from '../../lib/types'

const fmt = new Intl.NumberFormat('en-PK')

/** Dashboard. Milestone 1 shows the tenant's facilities; occupancy arrives with stock in Milestone 2. */
export default function DashboardScreen() {
  const { user, logout } = useAuth()
  const t = useTheme()
  const [facilities, setFacilities] = useState<Facility[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [refreshing, setRefreshing] = useState(false)

  const load = useCallback(async () => {
    setRefreshing(true)
    try {
      setFacilities(await api<Facility[]>('/api/facilities'))
      setError(null)
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Could not load facilities')
    } finally {
      setRefreshing(false)
    }
  }, [])

  useEffect(() => {
    load()
  }, [load])

  return (
    <View style={[styles.screen, { backgroundColor: t.bg }]}>
      <Stack.Screen
        options={{
          title: user?.tenantName ?? 'ColdStore',
          headerRight: () => (
            <Pressable accessibilityRole="button" onPress={logout} hitSlop={12}>
              <Text style={{ color: t.primary }}>Sign out</Text>
            </Pressable>
          ),
        }}
      />
      {error && <Text style={[styles.error, { color: t.danger }]}>{error}</Text>}
      <FlatList
        data={facilities ?? []}
        keyExtractor={(f) => f.id}
        refreshControl={<RefreshControl refreshing={refreshing} onRefresh={load} />}
        contentContainerStyle={{ padding: 16, gap: 12 }}
        ListHeaderComponent={<Text style={[styles.h1, { color: t.text }]}>Facilities</Text>}
        ListEmptyComponent={!refreshing ? <Text style={{ color: t.muted }}>No facilities yet.</Text> : undefined}
        renderItem={({ item }) => (
          <View style={[styles.card, { backgroundColor: t.surface, borderColor: t.border }]}>
            <Text style={[styles.name, { color: t.text }]}>{item.name}</Text>
            <Text style={{ color: t.muted }}>
              {item.code}
              {item.city ? ` · ${item.city}` : ''}
            </Text>
            <View style={styles.stats}>
              <Stat label="Chambers" value={String(item.chamberCount)} />
              <Stat label="Capacity (bags)" value={fmt.format(item.capacityBags)} />
            </View>
          </View>
        )}
      />
    </View>
  )
}

function Stat({ label, value }: { label: string; value: string }) {
  const t = useTheme()
  return (
    <View>
      <Text style={{ color: t.muted, fontSize: 12 }}>{label}</Text>
      <Text style={{ color: t.text, fontSize: 20, fontWeight: '600' }}>{value}</Text>
    </View>
  )
}

const styles = StyleSheet.create({
  screen: { flex: 1 },
  h1: { fontSize: 22, fontWeight: '700', marginBottom: 4 },
  error: { padding: 16 },
  card: { borderWidth: 1, borderRadius: 12, padding: 16, gap: 4 },
  name: { fontSize: 17, fontWeight: '600' },
  stats: { flexDirection: 'row', gap: 32, marginTop: 8 },
})
