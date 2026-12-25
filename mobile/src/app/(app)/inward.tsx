import { Stack } from 'expo-router'
import { useEffect, useState } from 'react'
import { Alert, Pressable, ScrollView, StyleSheet } from 'react-native'
import { Text, TextInput } from '../../components/Text'
import { useTheme, type Theme } from '../../components/theme'
import { Button, Card, Chips } from '../../components/ui'
import { cachedGet } from '../../lib/cache'
import type { Commodity, Customer, FacilityOccupancy } from '../../lib/types'
import { useCustomers } from '../../lib/useCustomers'
import { useSync } from '../../sync/SyncProvider'
import { useI18n } from '../../lib/i18n'

const fmt = new Intl.NumberFormat('en-PK')

/**
 * Inward gate pass entry. Works offline: the pass is queued on the phone with its own idempotency key and posted
 * when the network returns. Chamber space shown here may be out of date offline; the server re-checks on sync.
 */
export default function InwardScreen() {
  const t = useTheme()
  const { tr } = useI18n()
  const { enqueue, online } = useSync()
  const [facilities, setFacilities] = useState<FacilityOccupancy[]>([])
  const [commodities, setCommodities] = useState<Commodity[]>([])
  const [facilityId, setFacilityId] = useState<string | null>(null)
  const [commodityId, setCommodityId] = useState<string | null>(null)
  const [customer, setCustomer] = useState<Customer | null>(null)
  const [search, setSearch] = useState('')
  const [chamberId, setChamberId] = useState<string | null>(null)
  const [bags, setBags] = useState('')
  const [vehicle, setVehicle] = useState('')
  const [mark, setMark] = useState('')
  const [loadError, setLoadError] = useState<string | null>(null)
  const customers = useCustomers(search)

  useEffect(() => {
    Promise.all([cachedGet<FacilityOccupancy[]>('/api/occupancy'), cachedGet<Commodity[]>('/api/commodities')])
      .then(([f, c]) => {
        setFacilities(f.data)
        setCommodities(c.data)
        setFacilityId((id) => id ?? f.data[0]?.facilityId ?? null)
        setCommodityId((id) => id ?? c.data[0]?.id ?? null)
      })
      .catch((e) => setLoadError(e instanceof Error ? e.message : 'Could not load setup data'))
  }, [])

  const facility = facilities.find((f) => f.facilityId === facilityId)
  const chamber = facility?.chambers.find((c) => c.chamberId === chamberId)
  const count = Number(bags)
  const valid = !!facility && !!commodityId && !!customer && !!chamber && Number.isInteger(count) && count > 0

  async function save() {
    if (!valid) return
    await enqueue({
      method: 'POST',
      path: '/api/inward-passes',
      label: tr('Inward · {name} · {n} bags → {c}', { name: customer!.name, n: fmt.format(count), c: chamber!.code }),
      body: {
        facilityId: facility!.facilityId,
        customerId: customer!.id,
        commodityId,
        lines: [{ chamberId: chamber!.chamberId, bags: count }],
        receivedAt: new Date().toISOString(), // the gate time, not the sync time
        vehicleNumber: vehicle || null,
        bagMark: mark || null,
      },
    })
    Alert.alert(tr('Saved on this phone'), online ? tr('Sending now. It is posted only when it gets its number; check Sync.') : tr('No signal. It will be sent when the phone is back online; check Sync.'), [{ text: tr('OK') }])
    setBags('')
    setVehicle('')
    setMark('')
    setCustomer(null)
    setSearch('')
  }

  const s = makeStyles(t)
  return (
    <ScrollView style={{ backgroundColor: t.bg }} contentContainerStyle={{ padding: 16, gap: 12 }} keyboardShouldPersistTaps="handled">
      <Stack.Screen options={{ title: tr('New inward pass') }} />
      {loadError && <Text style={{ color: t.danger }}>{tr(loadError)}</Text>}

      <Card>
        <Text style={s.label}>{tr('Facility')}</Text>
        <Chips items={facilities.map((f) => ({ id: f.facilityId, label: f.name }))} value={facilityId} onChange={(id) => { setFacilityId(id); setChamberId(null) }} />
        <Text style={s.label}>{tr('Commodity')}</Text>
        <Chips items={commodities.map((c) => ({ id: c.id, label: c.variety ? `${c.name} (${c.variety})` : c.name }))} value={commodityId} onChange={setCommodityId} />
      </Card>

      <Card>
        <Text style={s.label}>{tr('Customer')}</Text>
        {customer ? (
          <Pressable accessibilityRole="button" onPress={() => setCustomer(null)}>
            <Text style={{ color: t.text, fontSize: 16, fontWeight: '600' }}>{customer.name} <Text style={{ color: t.muted, fontWeight: '400' }}>{customer.code}</Text></Text>
            <Text style={{ color: t.primary }}>{tr('Change')}</Text>
          </Pressable>
        ) : (
          <>
            <TextInput accessibilityLabel="Customer search" style={s.input} placeholder={tr('Type name, code or village')} placeholderTextColor={t.muted}
              value={search} onChangeText={setSearch} />
            {search.trim().length >= 2 && customers.items.slice(0, 6).map((c) => (
              <Pressable key={c.id} accessibilityRole="button" onPress={() => setCustomer(c)} style={s.option}>
                <Text style={{ color: t.text }}>{c.name} <Text style={{ color: t.muted }}>{c.code}{c.village ? ` · ${c.village}` : ''}</Text></Text>
              </Pressable>
            ))}
          </>
        )}
      </Card>

      <Card>
        <Text style={s.label}>{tr('Chamber')}</Text>
        <Chips
          items={(facility?.chambers ?? []).map((c) => ({ id: c.chamberId, label: c.capacityBags ? tr('{c} · {n} free', { c: c.code, n: fmt.format(c.freeBags) }) : c.code }))}
          value={chamberId}
          onChange={setChamberId}
        />
        <Text style={s.label}>{tr('Bags')}</Text>
        <TextInput accessibilityLabel="Bags" style={s.input} keyboardType="number-pad" value={bags} onChangeText={(v) => setBags(v.replace(/\D/g, ''))} placeholder="0" placeholderTextColor={t.muted} />
        {chamber && chamber.capacityBags > 0 && count > chamber.freeBags && (
          <Text style={{ color: t.danger }}>{tr('Only about {n} bags free in {c}.', { n: fmt.format(chamber.freeBags), c: chamber.code })}</Text>
        )}
        <Text style={s.label}>{tr('Vehicle number')}</Text>
        <TextInput accessibilityLabel="Vehicle number" style={s.input} autoCapitalize="characters" value={vehicle} onChangeText={setVehicle} placeholder="LEA-1234" placeholderTextColor={t.muted} />
        <Text style={s.label}>{tr('Bag mark')}</Text>
        <TextInput accessibilityLabel="Bag mark" style={s.input} value={mark} onChangeText={setMark} />
      </Card>

      <Button title={valid ? tr('Save pass ({n} bags)', { n: fmt.format(count) }) : tr('Save pass')} onPress={save} disabled={!valid} />
    </ScrollView>
  )
}

const makeStyles = (t: Theme) =>
  StyleSheet.create({
    label: { color: t.text, fontWeight: '500', marginTop: 6 },
    input: { borderWidth: 1, borderColor: t.border, borderRadius: 8, padding: 12, color: t.text, backgroundColor: t.surface, fontSize: 16 },
    option: { paddingVertical: 10, borderBottomWidth: 1, borderColor: t.border },
  })
