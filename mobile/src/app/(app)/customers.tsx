import { Stack } from 'expo-router'
import { useState } from 'react'
import { FlatList, RefreshControl, TextInput, View } from 'react-native'
import { Text } from '../../components/Text'
import { useTheme } from '../../components/theme'
import { Card } from '../../components/ui'
import { useCustomers } from '../../lib/useCustomers'
import { useI18n } from '../../lib/i18n'

export default function CustomersScreen() {
  const t = useTheme()
  const { tr } = useI18n()
  const [search, setSearch] = useState('')
  const { items, stale, error, loading, reload } = useCustomers(search)

  return (
    <View style={{ flex: 1, backgroundColor: t.bg }}>
      <Stack.Screen options={{ title: tr('Customers') }} />
      <FlatList
        data={items}
        keyExtractor={(c) => c.id}
        refreshControl={<RefreshControl refreshing={loading} onRefresh={reload} />}
        contentContainerStyle={{ padding: 16, gap: 10 }}
        keyboardShouldPersistTaps="handled"
        ListHeaderComponent={
          <View style={{ gap: 8 }}>
            <TextInput accessibilityLabel="Search customers" placeholder={tr('Search name, code, village or phone')} placeholderTextColor={t.muted}
              value={search} onChangeText={setSearch}
              style={{ borderWidth: 1, borderColor: t.border, borderRadius: 8, padding: 12, color: t.text, backgroundColor: t.surface, fontSize: 16 }} />
            {stale && <Text style={{ color: t.muted }}>{tr('Offline: showing saved list.')}</Text>}
            {error && <Text style={{ color: t.danger }}>{tr(error)}</Text>}
          </View>
        }
        ListEmptyComponent={!loading ? <Text style={{ color: t.muted }}>{tr('No customers found.')}</Text> : undefined}
        renderItem={({ item: c }) => (
          <Card>
            <Text style={{ color: t.text, fontSize: 16, fontWeight: '600' }}>{c.name} <Text style={{ color: t.muted, fontWeight: '400' }}>{c.code}</Text></Text>
            <Text style={{ color: t.muted }}>{[c.fatherName && tr('s/o {name}', { name: c.fatherName }), c.village, c.phone].filter(Boolean).join(' · ') || '—'}</Text>
          </Card>
        )}
      />
    </View>
  )
}
