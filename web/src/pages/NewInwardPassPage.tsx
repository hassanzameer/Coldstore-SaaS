import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api/client'
import type { Commodity, Customer, FacilityOccupancy, InwardPass } from '../api/types'
import { CustomerPicker } from '../components/CustomerPicker'
import { bags, newRequestId } from '../lib/format'
import { PageTitle } from '../components/Picture'
import { useT } from '../i18n/useT'

interface Line {
  chamberId: string
  bags: string
}

export function NewInwardPassPage() {
  const qc = useQueryClient()
  const { t } = useT()
  const occupancy = useQuery({ queryKey: ['occupancy'], queryFn: () => api<FacilityOccupancy[]>('/api/occupancy') })
  const commodities = useQuery({ queryKey: ['commodities'], queryFn: () => api<Commodity[]>('/api/commodities') })

  const [facilityId, setFacilityId] = useState('')
  const [customer, setCustomer] = useState<Customer | null>(null)
  const [commodityId, setCommodityId] = useState('')
  const [lines, setLines] = useState<Line[]>([{ chamberId: '', bags: '' }])
  const [vehicleNumber, setVehicle] = useState('')
  const [bagMark, setBagMark] = useState('')
  const [remarks, setRemarks] = useState('')
  // One key per submission attempt: a double click or a retry after a timeout cannot create a second pass.
  const [requestId, setRequestId] = useState(newRequestId)
  const [done, setDone] = useState<InwardPass | null>(null)

  const facility = occupancy.data?.find((f) => f.facilityId === (facilityId || occupancy.data?.[0]?.facilityId))
  const commodity = commodityId || commodities.data?.[0]?.id || ''
  const total = lines.reduce((s, l) => s + (Number(l.bags) || 0), 0)

  const post = useMutation({
    mutationFn: () =>
      api<InwardPass>('/api/inward-passes', {
        method: 'POST',
        headers: { 'Idempotency-Key': requestId },
        body: JSON.stringify({
          facilityId: facility!.facilityId,
          customerId: customer!.id,
          commodityId: commodity,
          lines: lines.filter((l) => l.chamberId && Number(l.bags) > 0).map((l) => ({ chamberId: l.chamberId, bags: Number(l.bags) })),
          vehicleNumber: vehicleNumber || null,
          bagMark: bagMark || null,
          remarks: remarks || null,
        }),
      }),
    onSuccess: (pass) => {
      setDone(pass)
      setRequestId(newRequestId())
      setLines([{ chamberId: '', bags: '' }])
      setVehicle('')
      setBagMark('')
      setRemarks('')
      qc.invalidateQueries({ queryKey: ['occupancy'] })
      qc.invalidateQueries({ queryKey: ['inward-passes'] })
      qc.invalidateQueries({ queryKey: ['inventory'] })
    },
  })

  function submit(e: FormEvent) {
    e.preventDefault()
    setDone(null)
    post.mutate()
  }

  const updateLine = (i: number, patch: Partial<Line>) => setLines(lines.map((l, j) => (i === j ? { ...l, ...patch } : l)))
  const canSubmit = !!facility && !!customer && !!commodity && total > 0 && lines.every((l) => !l.bags || l.chamberId)

  return (
    <section>
      <header className="page-header">
        <PageTitle picture="truck-in">
          <h1>{t('New inward gate pass')}</h1>
          <p className="muted">{t('Record bags arriving at the gate. Posting creates a lot and updates chamber stock.')}</p>
        </PageTitle>
      </header>

      {done && (
        <div className="card success" role="status">
          <strong>{t('Pass {n} posted.', { n: done.number })}</strong> {t('{b} bags of {c} for {name}.', { b: bags(done.totalBags), c: done.commodityName, name: done.customerName })}{' '}
          <Link to={`/print/inward/${done.id}`}>{t('Print slip')}</Link> · <Link to="/inward">{t('See all passes')}</Link>
        </div>
      )}

      <form className="card form-grid" onSubmit={submit} aria-label="Inward gate pass">
        <label>
          {t('Facility')}
          <select value={facility?.facilityId ?? ''} onChange={(e) => { setFacilityId(e.target.value); setLines([{ chamberId: '', bags: '' }]) }}>
            {occupancy.data?.map((f) => <option key={f.facilityId} value={f.facilityId}>{f.name}</option>)}
          </select>
        </label>
        <label>
          {t('Commodity')}
          <select value={commodity} onChange={(e) => setCommodityId(e.target.value)}>
            {commodities.data?.map((c) => (
              <option key={c.id} value={c.id}>{c.name}{c.variety ? ` (${c.variety})` : ''}</option>
            ))}
          </select>
        </label>

        <CustomerPicker value={customer} onChange={setCustomer} />

        <fieldset className="span-all lines">
          <legend>{t('Chambers and bags')}</legend>
          {lines.map((l, i) => {
            const chamber = facility?.chambers.find((c) => c.chamberId === l.chamberId)
            return (
              <div key={i} className="line">
                <select aria-label={`Chamber ${i + 1}`} value={l.chamberId} onChange={(e) => updateLine(i, { chamberId: e.target.value })}>
                  <option value="">{t('Choose chamber…')}</option>
                  {facility?.chambers.map((c) => (
                    <option key={c.chamberId} value={c.chamberId}>
                      {c.code} · {c.capacityBags ? t('{n} free', { n: bags(c.freeBags) }) : t('no limit')}
                    </option>
                  ))}
                </select>
                <input aria-label={`Bags ${i + 1}`} type="number" min={1} inputMode="numeric" placeholder={t('Bags')} value={l.bags}
                  onChange={(e) => updateLine(i, { bags: e.target.value })} />
                {chamber && chamber.capacityBags > 0 && Number(l.bags) > chamber.freeBags && (
                  <span className="error">{t('Only {n} free', { n: bags(chamber.freeBags) })}</span>
                )}
                {lines.length > 1 && (
                  <button type="button" className="link" onClick={() => setLines(lines.filter((_, j) => j !== i))}>{t('Remove')}</button>
                )}
              </div>
            )
          })}
          <div className="line-footer">
            <button type="button" className="link" onClick={() => setLines([...lines, { chamberId: '', bags: '' }])}>{t('+ Another chamber')}</button>
            <strong>{t('Total: {n} bags', { n: bags(total) })}</strong>
          </div>
        </fieldset>

        <label>{t('Vehicle number')}<input value={vehicleNumber} onChange={(e) => setVehicle(e.target.value)} placeholder="LEA-1234" /></label>
        <label>{t('Bag mark')}<input value={bagMark} onChange={(e) => setBagMark(e.target.value)} placeholder={t('Marka on the bags')} /></label>
        <label className="span-all">{t('Remarks')}<input value={remarks} onChange={(e) => setRemarks(e.target.value)} /></label>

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
