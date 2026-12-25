import { keepPreviousData, useMutation, useQueries, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api/client'
import type { Customer, FacilityOccupancy, GateRentQuote, Lot, Paged, TruckLoad } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { CustomerPicker } from '../components/CustomerPicker'
import { bags, newRequestId, rupees } from '../lib/format'
import { CommodityName, PageTitle } from '../components/Picture'
import { useT } from '../i18n/useT'

const key = (lotId: string, chamberId: string) => `${lotId}:${chamberId}`

interface Part { id: string; customer: Customer | null; qty: Record<string, string>; overrideDues: boolean; overrideReason: string }
const blankPart = (): Part => ({ id: newRequestId(), customer: null, qty: {}, overrideDues: false, overrideReason: '' })

/** One customer's lots and the bags entered against them. */
function partLines(part: Part, lots: Lot[] | undefined) {
  const rows = (lots ?? []).flatMap((lot) => lot.chambers.map((c) => ({ lot, chamber: c, available: c.bags - c.reserved })))
  const lines = rows
    .map((r) => ({ lotId: r.lot.id, chamberId: r.chamber.chamberId, bags: Number(part.qty[key(r.lot.id, r.chamber.chamberId)]) || 0 }))
    .filter((l) => l.bags > 0)
  const overLimit = rows.some((r) => (Number(part.qty[key(r.lot.id, r.chamber.chamberId)]) || 0) > r.available)
  return { rows, lines, overLimit }
}

/** One customer's part of the truck: its lines plus what must be paid first (dues and season rent, decision D1). */
function partState(part: Part, lots: Lot[] | undefined, quote: GateRentQuote | undefined) {
  const { rows, lines, overLimit } = partLines(part, lots)
  const total = lines.reduce((s, l) => s + l.bags, 0)
  const blocked = !!quote && quote.toCollect > 0
  const ok = !!part.customer && !overLimit && total > 0 && (!blocked || (part.overrideDues && part.overrideReason.trim().length >= 5))
  return { rows, lines, total, ok, blocked, quote, loaded: lots !== undefined }
}
type PartState = ReturnType<typeof partState>

export function NewTruckLoadPage() {
  const { t } = useT()
  const qc = useQueryClient()
  const occupancy = useQuery({ queryKey: ['occupancy'], queryFn: () => api<FacilityOccupancy[]>('/api/occupancy') })
  const [facilityId, setFacilityId] = useState('')
  const [vehicle, setVehicle] = useState('')
  const [collectedBy, setCollectedBy] = useState('')
  const [collectorCnic, setCollectorCnic] = useState('')
  const [remarks, setRemarks] = useState('')
  const [parts, setParts] = useState<Part[]>([blankPart()])
  const [requestId, setRequestId] = useState(newRequestId)
  const [done, setDone] = useState<TruckLoad | null>(null)

  const facility = occupancy.data?.find((f) => f.facilityId === (facilityId || occupancy.data?.[0]?.facilityId))
  const fid = facility?.facilityId
  const lotQs = useQueries({
    queries: parts.map((p) => ({
      queryKey: ['lots', 'customer', p.customer?.id, fid],
      queryFn: () => api<Paged<Lot>>(`/api/lots?pageSize=200&customerId=${p.customer!.id}&facilityId=${fid}`),
      enabled: !!p.customer && !!fid,
    })),
  })
  const entered = parts.map((p, i) => partLines(p, lotQs[i]?.data?.items))
  const quoteQs = useQueries({
    queries: parts.map((p, i) => ({
      queryKey: ['dues', 'rent-quote', p.customer?.id, entered[i].lines],
      queryFn: () => api<GateRentQuote>('/api/outward-passes/rent-quote', {
        method: 'POST', body: JSON.stringify({ customerId: p.customer!.id, lines: entered[i].lines }),
      }),
      enabled: !!p.customer && !entered[i].overLimit,
      placeholderData: keepPreviousData,
    })),
  })
  const results = parts.map((p, i) => partState(p, lotQs[i]?.data?.items, quoteQs[i]?.data))
  const total = results.reduce((s, r) => s + r.total, 0)
  const ids = parts.map((p) => p.customer?.id).filter(Boolean)
  const duplicate = new Set(ids).size !== ids.length
  const ready = !!facility && vehicle.trim().length >= 2 && !duplicate && results.every((r) => r.ok)

  const update = (id: string, patch: Partial<Part>) => setParts((ps) => ps.map((p) => (p.id === id ? { ...p, ...patch } : p)))

  const post = useMutation({
    mutationFn: () =>
      api<TruckLoad>('/api/truck-loads', {
        method: 'POST',
        headers: { 'Idempotency-Key': requestId },
        body: JSON.stringify({
          facilityId: facility!.facilityId,
          vehicleNumber: vehicle,
          collectedBy: collectedBy || null,
          collectorCnic: collectorCnic || null,
          remarks: remarks || null,
          parts: parts.map((p, i) => ({
            customerId: p.customer!.id,
            lines: results[i].lines,
            overrideDues: p.overrideDues,
            overrideReason: p.overrideDues ? p.overrideReason : null,
          })),
        }),
      }),
    onSuccess: (load) => {
      setDone(load)
      setParts([blankPart()])
      setVehicle(''); setCollectedBy(''); setCollectorCnic(''); setRemarks('')
      setRequestId(newRequestId())
      for (const k of ['occupancy', 'lots', 'inventory', 'outward-passes', 'truck-loads', 'reservations']) qc.invalidateQueries({ queryKey: [k] })
    },
  })

  function submit(e: FormEvent) {
    e.preventDefault()
    setDone(null)
    post.mutate()
  }

  return (
    <section>
      <header className="page-header">
        <PageTitle picture="truck-out">
          <h1>{t('Truck with several customers')}</h1>
          <p className="muted">{t('One vehicle, several customers: each customer gets their own outward pass, all posted together. If one cannot go out, nothing is posted.')}</p>
        </PageTitle>
      </header>

      {done && (
        <div className="card success" role="status">
          <strong>{t('Truck {n} posted.', { n: done.number })}</strong>{' '}
          {t('{b} bags for {c} customers:', { b: bags(done.totalBags), c: done.customers })}{' '}
          {done.passes.map((p, i) => <span key={p.id}>{i > 0 && ', '}<Link to={`/print/outward/${p.id}`}>{p.number}</Link> ({p.customerName})</span>)}.{' '}
          <Link to="/outward">{t('See all outward passes')}</Link>
        </div>
      )}

      <form className="card form-grid" onSubmit={submit} aria-label="Truck load">
        <label>
          {t('Facility')}
          <select value={facility?.facilityId ?? ''} onChange={(e) => { setFacilityId(e.target.value); setParts([blankPart()]) }}>
            {occupancy.data?.map((f) => <option key={f.facilityId} value={f.facilityId}>{f.name}</option>)}
          </select>
        </label>
        <label>{t('Vehicle number')}<input required value={vehicle} onChange={(e) => setVehicle(e.target.value)} placeholder="LEA-1234" /></label>
        <label>{t('Collected by')}<input value={collectedBy} onChange={(e) => setCollectedBy(e.target.value)} placeholder={t('Driver, buyer or agent')} /></label>
        <label>{t('Collector CNIC')}<input value={collectorCnic} onChange={(e) => setCollectorCnic(e.target.value)} placeholder="35202-1234567-1" /></label>
        <label className="span-all">{t('Remarks')}<input value={remarks} onChange={(e) => setRemarks(e.target.value)} /></label>

        <div className="span-all stack">
          {facility && parts.map((p, i) => (
            <TruckPart key={p.id} index={i} part={p} state={results[i]} outstanding={results[i].quote?.toCollect ?? 0} onChange={(patch) => update(p.id, patch)}
              onRemove={parts.length > 1 ? () => setParts(parts.filter((x) => x.id !== p.id)) : undefined} />
          ))}
          {duplicate && <p className="error">{t('Each customer can appear only once; put all their bags in one part.')}</p>}
          <div className="line-footer">
            <button type="button" className="secondary" onClick={() => setParts([...parts, blankPart()])}>{t('Add another customer')}</button>
            <strong>{t('Truck total: {n} bags', { n: bags(total) })}</strong>
          </div>
        </div>

        {post.isError && <p role="alert" className="error span-all">{post.error.message}</p>}
        <div className="actions span-all">
          <button type="submit" className="primary" disabled={!ready || post.isPending}>
            {post.isPending ? t('Posting…') : t('Post truck ({n} bags)', { n: bags(total) })}
          </button>
        </div>
      </form>
    </section>
  )
}

function TruckPart({ index, part, state, outstanding, onChange, onRemove }: {
  index: number
  part: Part
  state: PartState
  outstanding: number
  onChange: (patch: Partial<Part>) => void
  onRemove?: () => void
}) {
  const { t } = useT()
  const { hasRole } = useAuth()
  const mayOverride = hasRole('Owner', 'Admin')
  const customer = part.customer
  const { rows, total, blocked } = state

  const setQty = (k: string, v: string) => onChange({ qty: { ...part.qty, [k]: v } })

  return (
    <fieldset className="truck-part" aria-label={`Customer ${index + 1}`}>
      <h3>
        <span>{t('Customer {n}', { n: index + 1 })}</span>
        {onRemove && <button type="button" className="link danger" onClick={onRemove}>{t('Remove')}</button>}
      </h3>
      <CustomerPicker value={customer} onChange={(c) => onChange({ customer: c, qty: {}, overrideDues: false, overrideReason: '' })} />

      {blocked && (
        <div className="card warning" role="alert">
          <strong>{t('Collect {amount} from {name} before these bags go out.', { name: customer?.name ?? '', amount: rupees(outstanding) })}</strong>
          {(state.quote?.seasonRentOnTheseBags ?? 0) > 0 && <> {t('Includes season rent on these bags: {amount}.', { amount: rupees(state.quote!.seasonRentOnTheseBags) })}</>}
          {mayOverride ? (
            <>
              <label className="check">
                <input type="checkbox" checked={part.overrideDues} onChange={(e) => onChange({ overrideDues: e.target.checked })} /> {t('Release anyway (recorded in the audit log)')}
              </label>
              {part.overrideDues && (
                <label>{t('Reason for override')}<input value={part.overrideReason} onChange={(e) => onChange({ overrideReason: e.target.value })} /></label>
              )}
            </>
          ) : <span> {t('Collect payment first, or ask an Owner or Admin to release.')}</span>}
        </div>
      )}

      {customer && rows.length === 0 && state.loaded && <p className="muted">{t('{name} has no bags in this facility.', { name: customer.name })}</p>}
      {rows.length > 0 && (
        <table>
          <thead><tr><th>{t('Lot')}</th><th>{t('Commodity')}</th><th>{t('Chamber')}</th><th className="num">{t('Can go out')}</th><th>{t('Bags out')}</th></tr></thead>
          <tbody>
            {rows.map(({ lot, chamber, available }) => {
              const k = key(lot.id, chamber.chamberId)
              const n = Number(part.qty[k]) || 0
              return (
                <tr key={k}>
                  <td>{lot.number}{lot.bagMark ? <span className="muted"> · {lot.bagMark}</span> : null}</td>
                  <td><CommodityName name={lot.commodityName} /></td>
                  <td>{chamber.chamberCode}</td>
                  <td className="num">{bags(available)}</td>
                  <td>
                    <div className="qty">
                      <input aria-label={`Bags out ${lot.number} ${chamber.chamberCode}`} type="number" min={0} max={available} inputMode="numeric"
                        value={part.qty[k] ?? ''} onChange={(e) => setQty(k, e.target.value)} />
                      <button type="button" className="link" onClick={() => setQty(k, String(available))}>{t('All')}</button>
                    </div>
                    {n > available && <span className="error">{t('Only {n} can go out', { n: bags(available) })}</span>}
                  </td>
                </tr>
              )
            })}
          </tbody>
        </table>
      )}
      {customer && <p className="muted">{t('{n} bags for this customer', { n: bags(total) })}</p>}
    </fieldset>
  )
}
