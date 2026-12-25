import { Stack } from 'expo-router'
import { useState } from 'react'
import { FlatList, RefreshControl, View } from 'react-native'
import { Text } from '../../components/Text'
import { useTheme } from '../../components/theme'
import { CustomerRow } from '../../components/Customer'
import { Card, Empty, IconInput, Notice } from '../../components/ui'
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
            <IconInput icon="search" accessibilityLabel="Search customers" placeholder={tr('Search name, code, village or phone')} value={search} onChangeText={setSearch} />
            {stale && <Text style={{ color: t.muted }}>{tr('Offline: showing saved list.')}</Text>}
            {error && <Notice>{tr(error)}</Notice>}
          </View>
        }
        ListEmptyComponent={!loading ? <Empty picture="farmers" text={tr('No customers found.')} /> : undefined}
        renderItem={({ item: c }) => (
          <Card>
            <CustomerRow customer={c} details />
          </Card>
        )}
      />
    </View>
  )
}
