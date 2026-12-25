import { Stack } from 'expo-router'
import { useEffect, useState } from 'react'
import { Alert, Pressable, ScrollView, StyleSheet, View } from 'react-native'
import { Text, TextInput } from '../../components/Text'
import { useTheme, type Theme } from '../../components/theme'
import { Button, Card, Chips } from '../../components/ui'
import { api } from '../../lib/api'
import { cachedGet } from '../../lib/cache'
import type { Customer, CustomerDues, FacilityOccupancy, GateRentQuote, Lot, Paged } from '../../lib/types'
import { useCustomers } from '../../lib/useCustomers'
import { pendingOutward } from '../../sync/pendingOutward'
import { useSync } from '../../sync/SyncProvider'
import { useI18n } from '../../lib/i18n'

const fmt = new Intl.NumberFormat('en-PK')
const key = (lotId: string, chamberId: string) => `${lotId}:${chamberId}`

/**
 * Outward gate pass entry. Works offline like inward: the pass is queued with its own idempotency key. Balances
 * come from the last time the customer's lots were loaded, minus passes still waiting in the outbox; the server
 * re-checks stock, reservations and dues on sync and any rejection appears as a conflict to review.
 */
export default function OutwardScreen() {
  const t = useTheme()
  const { tr } = useI18n()
  const { enqueue, online, items } = useSync()
  const [facilities, setFacilities] = useState<FacilityOccupancy[]>([])
  const [facilityId, setFacilityId] = useState<string | null>(null)
  const [customer, setCustomer] = useState<Customer | null>(null)
  const [search, setSearch] = useState('')
  const [lots, setLots] = useState<Lot[]>([])
  const [lotsStale, setLotsStale] = useState(false)
  const [dues, setDues] = useState<CustomerDues | null>(null)
  const [quote, setQuote] = useState<GateRentQuote | null>(null)
  const [qty, setQty] = useState<Record<string, string>>({})
  const [collectedBy, setCollectedBy] = useState('')
  const [vehicle, setVehicle] = useState('')
  const [error, setError] = useState<string | null>(null)
  const customers = useCustomers(search)

  useEffect(() => {
    cachedGet<FacilityOccupancy[]>('/api/occupancy')
      .then((f) => {
        setFacilities(f.data)
        setFacilityId((id) => id ?? f.data[0]?.facilityId ?? null)
      })
      .catch((e) => setError(e instanceof Error ? e.message : 'Could not load facilities'))
  }, [])

  useEffect(() => {
    setLots([])
    setDues(null)
    setQty({})
    if (!customer || !facilityId) return
    cachedGet<Paged<Lot>>(`/api/lots?pageSize=200&customerId=${customer.id}&facilityId=${facilityId}`)
      .then((r) => { setLots(r.data.items); setLotsStale(r.stale); setError(null) })
      .catch(() => setError('No saved stock for this customer. Connect once to load their lots.'))
    cachedGet<CustomerDues>(`/api/customers/${customer.id}/dues`).then((r) => setDues(r.data)).catch(() => setDues(null))
  }, [customer, facilityId])

  const queued = pendingOutward(items)
  const rows = lots.flatMap((lot) =>
    lot.chambers.map((c) => ({ lot, chamber: c, available: Math.max(c.bags - c.reserved - (queued.get(key(lot.id, c.chamberId)) ?? 0), 0) })),
  )
  const lines = rows
    .map((r) => ({ lotId: r.lot.id, chamberId: r.chamber.chamberId, bags: Number(qty[key(r.lot.id, r.chamber.chamberId)]) || 0, row: r }))
    .filter((l) => l.bags > 0)
  const total = lines.reduce((s, l) => s + l.bags, 0)
  const over = lines.some((l) => l.bags > l.row.available)

  // Season rent on these bags must be paid before they go (decision D1). Asked only with a signal; offline, the
  // server checks it when the pass syncs and a refusal shows on the Sync screen.
  const linesKey = JSON.stringify(lines.map(({ lotId, chamberId, bags }) => ({ lotId, chamberId, bags })))
  useEffect(() => {
    setQuote(null)
    if (!customer || !online || over) return
    let live = true
    const timer = setTimeout(() => {
      api<GateRentQuote>('/api/outward-passes/rent-quote', { method: 'POST', body: JSON.stringify({ customerId: customer.id, lines: JSON.parse(linesKey) }) })
        .then((q) => { if (live) setQuote(q) })
        .catch(() => { if (live) setQuote(null) })
    }, 400)
    return () => { live = false; clearTimeout(timer) }
  }, [customer, online, over, linesKey])
  const mustCollect = !!quote && quote.toCollect > 0
  // Online and known to be refused: do not queue it. Only an Owner/Admin can release unpaid bags, from the web app.
  const valid = !!facilityId && !!customer && total > 0 && !over && !mustCollect

  async function save() {
    if (!valid) return
    await enqueue({
      method: 'POST',
      path: '/api/outward-passes',
      label: tr('Outward · {name} · {n} bags', { name: customer!.name, n: fmt.format(total) }),
      body: {
        facilityId,
        customerId: customer!.id,
        lines: lines.map(({ lotId, chamberId, bags }) => ({ lotId, chamberId, bags })),
        dispatchedAt: new Date().toISOString(), // the gate time, not the sync time
        collectedBy: collectedBy || null,
        vehicleNumber: vehicle || null,
      },
    })
    Alert.alert(tr('Saved on this phone'), online ? tr('Sending now. It is posted only when it gets its number; check Sync.') : tr('No signal. It will be sent when the phone is back online; check Sync.'), [{ text: tr('OK') }])
    setQty({})
    setCollectedBy('')
    setVehicle('')
  }

  const s = makeStyles(t)
  return (
    <ScrollView style={{ backgroundColor: t.bg }} contentContainerStyle={{ padding: 16, gap: 12 }} keyboardShouldPersistTaps="handled">
      <Stack.Screen options={{ title: tr('New outward pass') }} />
      {error && <Text style={{ color: t.danger }}>{tr(error)}</Text>}

      <Card>
        <Text style={s.label}>{tr('Facility')}</Text>
        <Chips items={facilities.map((f) => ({ id: f.facilityId, label: f.name }))} value={facilityId} onChange={setFacilityId} />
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
        {!quote && dues?.blocksOutward && (
          <Text style={{ color: t.danger }}>
            {tr('Owes Rs {amount}. The pass will be refused until it is paid or an Owner/Admin releases it from the web app.', { amount: fmt.format(dues.outstanding) })}
          </Text>
        )}
      </Card>

      {customer && (
        <Card>
          <Text style={s.label}>{tr('Bags out')}</Text>
          {lotsStale && <Text style={{ color: t.muted }}>{tr('Offline: balances are from the last sync.')}</Text>}
          {rows.length === 0 && <Text style={{ color: t.muted }}>{tr('No bags in store for this customer here.')}</Text>}
          {rows.map(({ lot, chamber, available }) => {
            const k = key(lot.id, chamber.chamberId)
            const n = Number(qty[k]) || 0
            return (
              <View key={k} style={s.row}>
                <View style={{ flex: 1 }}>
                  <Text style={{ color: t.text, fontWeight: '600' }}>{lot.number} · {chamber.chamberCode}</Text>
                  <Text style={{ color: t.muted }}>{tr('{c} · {n} can go out', { c: lot.commodityName, n: fmt.format(available) })}{chamber.reserved ? ` (${tr('{n} reserved', { n: fmt.format(chamber.reserved) })})` : ''}</Text>
                  {n > available && <Text style={{ color: t.danger }}>{tr('Only {n} available', { n: fmt.format(available) })}</Text>}
                </View>
                <TextInput accessibilityLabel={`Bags out ${lot.number} ${chamber.chamberCode}`} style={[s.input, { width: 90 }]} keyboardType="number-pad"
                  value={qty[k] ?? ''} onChangeText={(v) => setQty({ ...qty, [k]: v.replace(/\D/g, '') })} placeholder="0" placeholderTextColor={t.muted} />
                <Pressable accessibilityRole="button" onPress={() => setQty({ ...qty, [k]: String(available) })} hitSlop={8}>
                  <Text style={{ color: t.primary }}>{tr('All')}</Text>
                </Pressable>
              </View>
            )
          })}
          <Text style={s.label}>{tr('Collected by')}</Text>
          <TextInput accessibilityLabel="Collected by" style={s.input} value={collectedBy} onChangeText={setCollectedBy} placeholder={tr('Farmer, buyer or agent')} placeholderTextColor={t.muted} />
          <Text style={s.label}>{tr('Vehicle number')}</Text>
          <TextInput accessibilityLabel="Vehicle number" style={s.input} autoCapitalize="characters" value={vehicle} onChangeText={setVehicle} placeholder="LEA-1234" placeholderTextColor={t.muted} />
        </Card>
      )}

      {mustCollect && (
        <Card>
          <Text style={{ color: t.danger, fontWeight: '600' }}>{tr('Collect Rs {amount} before these bags go out.', { amount: fmt.format(quote!.toCollect) })}</Text>
          {quote!.seasonRentOnTheseBags > 0 && <Text style={{ color: t.text }}>{tr('Season rent on these bags: Rs {amount}', { amount: fmt.format(quote!.seasonRentOnTheseBags) })}</Text>}
          {quote!.balance + quote!.earlierSeasonRent > 0 && <Text style={{ color: t.text }}>{tr('Earlier dues and rent: Rs {amount}', { amount: fmt.format(quote!.balance + quote!.earlierSeasonRent) })}</Text>}
          <Text style={{ color: t.muted }}>{tr('Record the payment in the office first, or ask an Owner/Admin to release it from the web app.')}</Text>
        </Card>
      )}
      {!mustCollect && quote && quote.seasonRentOnTheseBags > 0 && (
        <Text style={{ color: t.muted }}>{tr('Season rent on these bags (Rs {amount}) is covered by payments already made.', { amount: fmt.format(quote.seasonRentOnTheseBags) })}</Text>
      )}
      {customer && total > 0 && !online && (
        <Text style={{ color: t.muted }}>{tr('No signal: dues and season rent are checked when this pass syncs.')}</Text>
      )}

      <Button title={valid ? tr('Save pass ({n} bags)', { n: fmt.format(total) }) : tr('Save pass')} onPress={save} disabled={!valid} />
    </ScrollView>
  )
}

const makeStyles = (t: Theme) =>
  StyleSheet.create({
    label: { color: t.text, fontWeight: '500', marginTop: 6 },
    input: { borderWidth: 1, borderColor: t.border, borderRadius: 8, padding: 12, color: t.text, backgroundColor: t.surface, fontSize: 16 },
    option: { paddingVertical: 10, borderBottomWidth: 1, borderColor: t.border },
    row: { flexDirection: 'row', alignItems: 'center', gap: 10, paddingVertical: 8, borderBottomWidth: 1, borderColor: t.border },
  })
