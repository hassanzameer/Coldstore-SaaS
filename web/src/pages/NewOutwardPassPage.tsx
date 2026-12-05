import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api/client'
import type { Customer, CustomerDues, FacilityOccupancy, Lot, OutwardPass, Paged, Reservation } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { CustomerPicker } from '../components/CustomerPicker'
import { bags, newRequestId, rupees } from '../lib/format'
import { useT } from '../i18n/useT'

/** Key for one lot in one chamber. */
const key = (lotId: string, chamberId: string) => `${lotId}:${chamberId}`

export function NewOutwardPassPage() {
  const qc = useQueryClient()
  const { t } = useT()
  const { hasRole } = useAuth()
  const mayOverride = hasRole('Owner', 'Admin')
  const occupancy = useQuery({ queryKey: ['occupancy'], queryFn: () => api<FacilityOccupancy[]>('/api/occupancy') })

  const [facilityId, setFacilityId] = useState('')
  const [customer, setCustomer] = useState<Customer | null>(null)
  const [qty, setQty] = useState<Record<string, string>>({})
  const [reservationId, setReservationId] = useState('')
  const [collectedBy, setCollectedBy] = useState('')
  const [collectorCnic, setCollectorCnic] = useState('')
  const [vehicleNumber, setVehicle] = useState('')
  const [remarks, setRemarks] = useState('')
  const [overrideDues, setOverrideDues] = useState(false)
  const [overrideReason, setOverrideReason] = useState('')
  const [requestId, setRequestId] = useState(newRequestId)
  const [done, setDone] = useState<OutwardPass | null>(null)

  const facility = occupancy.data?.find((f) => f.facilityId === (facilityId || occupancy.data?.[0]?.facilityId))
  const lots = useQuery({
    queryKey: ['lots', 'customer', customer?.id, facility?.facilityId],
    queryFn: () => api<Paged<Lot>>(`/api/lots?pageSize=200&customerId=${customer!.id}&facilityId=${facility!.facilityId}`),
    enabled: !!customer && !!facility,
  })
  const dues = useQuery({
    queryKey: ['dues', customer?.id],
    queryFn: () => api<CustomerDues>(`/api/customers/${customer!.id}/dues`),
    enabled: !!customer,
  })
  const reservations = useQuery({
    queryKey: ['reservations', 'customer', customer?.id],
    queryFn: () => api<Paged<Reservation>>(`/api/reservations?pageSize=50&customerId=${customer!.id}`),
    enabled: !!customer,
  })
  const reservation = reservations.data?.items.find((r) => r.id === reservationId)

  const rows = (lots.data?.items ?? []).flatMap((lot) =>
    lot.chambers.map((c) => {
      // Bags held by the chosen reservation are available to this pass.
      const ownHold = reservation && reservation.lotId === lot.id && reservation.chamberId === c.chamberId ? Math.min(reservation.bags, c.reserved) : 0
      return { lot, chamber: c, available: c.bags - c.reserved + ownHold }
    }),
  )
  const lines = rows
    .map((r) => ({ lotId: r.lot.id, chamberId: r.chamber.chamberId, bags: Number(qty[key(r.lot.id, r.chamber.chamberId)]) || 0 }))
    .filter((l) => l.bags > 0)
  const total = lines.reduce((s, l) => s + l.bags, 0)
  const overLimit = rows.some((r) => (Number(qty[key(r.lot.id, r.chamber.chamberId)]) || 0) > r.available)
  const blocked = !!dues.data?.blocksOutward

  function reset() {
    setQty({})
    setReservationId('')
    setCollectedBy('')
    setCollectorCnic('')
    setVehicle('')
    setRemarks('')
    setOverrideDues(false)
    setOverrideReason('')
  }

  const post = useMutation({
    mutationFn: () =>
      api<OutwardPass>('/api/outward-passes', {
        method: 'POST',
        headers: { 'Idempotency-Key': requestId },
        body: JSON.stringify({
          facilityId: facility!.facilityId,
          customerId: customer!.id,
          lines,
          reservationId: reservationId || null,
          collectedBy: collectedBy || null,
          collectorCnic: collectorCnic || null,
          vehicleNumber: vehicleNumber || null,
          remarks: remarks || null,
          overrideDues,
          overrideReason: overrideDues ? overrideReason : null,
        }),
      }),
    onSuccess: (pass) => {
      setDone(pass)
      setRequestId(newRequestId())
      reset()
      for (const k of ['occupancy', 'lots', 'inventory', 'outward-passes', 'reservations']) qc.invalidateQueries({ queryKey: [k] })
    },
  })

  function submit(e: FormEvent) {
    e.preventDefault()
    setDone(null)
    post.mutate()
  }

  const canSubmit = !!facility && !!customer && total > 0 && !overLimit && (!blocked || (overrideDues && overrideReason.trim().length >= 5))

  return (
    <section>
      <header className="page-header">
        <h1>{t('New outward gate pass')}</h1>
        <p className="muted">{t("Release a customer's bags, from one bag up to whole lots. Stock is checked when you post.")}</p>
      </header>

      {done && (
        <div className="card success" role="status">
          <strong>{t('Pass {n} posted.', { n: done.number })}</strong> {t('{b} bags released for {name}.', { b: bags(done.totalBags), name: done.customerName })}{' '}
          <Link to={`/print/outward/${done.id}`}>{t('Print slip')}</Link> · <Link to="/outward">{t('See all outward passes')}</Link>
        </div>
      )}

      <form className="card form-grid" onSubmit={submit} aria-label="Outward gate pass">
        <label>
          {t('Facility')}
          <select value={facility?.facilityId ?? ''} onChange={(e) => { setFacilityId(e.target.value); setQty({}) }}>
            {occupancy.data?.map((f) => <option key={f.facilityId} value={f.facilityId}>{f.name}</option>)}
          </select>
        </label>
        <div />

        <CustomerPicker value={customer} onChange={(c) => { setCustomer(c); reset() }} />

        {blocked && (
          <div className="span-all card warning" role="alert">
            <strong>{t('{name} owes {amount}.', { name: customer?.name ?? '', amount: rupees(dues.data!.outstanding) })}</strong> {t('Unpaid dues block outward passes.')}
            {mayOverride ? (
              <>
                <label className="check">
                  <input type="checkbox" checked={overrideDues} onChange={(e) => setOverrideDues(e.target.checked)} /> {t('Release anyway (recorded in the audit log)')}
                </label>
                {overrideDues && (
                  <label>
                    {t('Reason for override')}
                    <input value={overrideReason} onChange={(e) => setOverrideReason(e.target.value)} placeholder={t('e.g. Will pay after selling the crop')} />
                  </label>
                )}
              </>
            ) : (
              <span> {t('Collect payment first, or ask an Owner or Admin to release.')}</span>
            )}
          </div>
        )}

        {customer && (
          <fieldset className="span-all lines">
            <legend>{t('Lots and bags to release')}</legend>
            {lots.isLoading && <p className="muted">{t('Loading lots…')}</p>}
            {rows.length === 0 && lots.isSuccess && <p className="muted">{t('{name} has no bags in this facility.', { name: customer.name })}</p>}
            {rows.length > 0 && (
              <table>
                <thead>
                  <tr><th>{t('Lot')}</th><th>{t('Commodity')}</th><th>{t('Chamber')}</th><th className="num">{t('In store')}</th><th className="num">{t('Reserved')}</th><th className="num">{t('Can go out')}</th><th>{t('Bags out')}</th></tr>
                </thead>
                <tbody>
                  {rows.map(({ lot, chamber, available }) => {
                    const k = key(lot.id, chamber.chamberId)
                    const n = Number(qty[k]) || 0
                    return (
                      <tr key={k}>
                        <td>{lot.number}{lot.bagMark ? <span className="muted"> · {lot.bagMark}</span> : null}</td>
                        <td>{lot.commodityName}</td>
                        <td>{chamber.chamberCode}</td>
                        <td className="num">{bags(chamber.bags)}</td>
                        <td className="num">{chamber.reserved ? bags(chamber.reserved) : '—'}</td>
                        <td className="num">{bags(available)}</td>
                        <td>
                          <div className="qty">
                            <input aria-label={`Bags out ${lot.number} ${chamber.chamberCode}`} type="number" min={0} max={available} inputMode="numeric"
                              value={qty[k] ?? ''} onChange={(e) => setQty({ ...qty, [k]: e.target.value })} />
                            <button type="button" className="link" onClick={() => setQty({ ...qty, [k]: String(available) })}>{t('All')}</button>
                          </div>
                          {n > available && <span className="error">{t('Only {n} can go out', { n: bags(available) })}</span>}
                        </td>
                      </tr>
                    )
                  })}
                </tbody>
              </table>
            )}
            <div className="line-footer">
              {(reservations.data?.items.length ?? 0) > 0 ? (
                <label className="inline">
                  {t('Fulfils reservation')}
                  <select value={reservationId} onChange={(e) => setReservationId(e.target.value)}>
                    <option value="">{t('None')}</option>
                    {reservations.data!.items.map((r) => (
                      <option key={r.id} value={r.id}>{r.lotNumber} · {r.chamberCode} · {bags(r.bags)} bags{r.heldFor ? ` for ${r.heldFor}` : ''}</option>
                    ))}
                  </select>
                </label>
              ) : <span />}
              <strong>{t('Total: {n} bags', { n: bags(total) })}</strong>
            </div>
          </fieldset>
        )}

        <label>{t('Collected by')}<input value={collectedBy} onChange={(e) => setCollectedBy(e.target.value)} placeholder={t('Farmer, buyer or agent')} /></label>
        <label>{t('Collector CNIC')}<input value={collectorCnic} onChange={(e) => setCollectorCnic(e.target.value)} placeholder="35202-1234567-1" /></label>
        <label>{t('Vehicle number')}<input value={vehicleNumber} onChange={(e) => setVehicle(e.target.value)} placeholder="LEA-1234" /></label>
        <label>{t('Remarks')}<input value={remarks} onChange={(e) => setRemarks(e.target.value)} /></label>

        {post.isError && <p role="alert" className="error span-all">{post.error.message}</p>}
        <div className="actions span-all">
          <button type="submit" className="primary" disabled={!canSubmit || post.isPending}>
            {post.isPending ? t('Posting…') : t('Post pass ({n} bags)', { n: bags(total) })}
          </button>
        </div>
      </form>
    </section>
  )
}
