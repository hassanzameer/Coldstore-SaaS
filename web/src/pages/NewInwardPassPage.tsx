import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useMemo, useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api/client'
import type { Commodity, Customer, FacilityOccupancy, InwardPass, Paged } from '../api/types'
import { bags, newRequestId } from '../lib/format'
import { useDebounced } from '../lib/useDebounced'

interface Line {
  chamberId: string
  bags: string
}

export function NewInwardPassPage() {
  const qc = useQueryClient()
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
        <h1>New inward gate pass</h1>
        <p className="muted">Record bags arriving at the gate. Posting creates a lot and updates chamber stock.</p>
      </header>

      {done && (
        <div className="card success" role="status">
          <strong>Pass {done.number} posted.</strong> {bags(done.totalBags)} bags of {done.commodityName} for {done.customerName}.{' '}
          <Link to="/inward">See all passes</Link>
        </div>
      )}

      <form className="card form-grid" onSubmit={submit} aria-label="Inward gate pass">
        <label>
          Facility
          <select value={facility?.facilityId ?? ''} onChange={(e) => { setFacilityId(e.target.value); setLines([{ chamberId: '', bags: '' }]) }}>
            {occupancy.data?.map((f) => <option key={f.facilityId} value={f.facilityId}>{f.name}</option>)}
          </select>
        </label>
        <label>
          Commodity
          <select value={commodity} onChange={(e) => setCommodityId(e.target.value)}>
            {commodities.data?.map((c) => (
              <option key={c.id} value={c.id}>{c.name}{c.variety ? ` (${c.variety})` : ''}</option>
            ))}
          </select>
        </label>

        <CustomerPicker value={customer} onChange={setCustomer} />

        <fieldset className="span-all lines">
          <legend>Chambers and bags</legend>
          {lines.map((l, i) => {
            const chamber = facility?.chambers.find((c) => c.chamberId === l.chamberId)
            return (
              <div key={i} className="line">
                <select aria-label={`Chamber ${i + 1}`} value={l.chamberId} onChange={(e) => updateLine(i, { chamberId: e.target.value })}>
                  <option value="">Choose chamber…</option>
                  {facility?.chambers.map((c) => (
                    <option key={c.chamberId} value={c.chamberId}>
                      {c.code} · {c.capacityBags ? `${bags(c.freeBags)} free` : 'no limit'}
                    </option>
                  ))}
                </select>
                <input aria-label={`Bags ${i + 1}`} type="number" min={1} inputMode="numeric" placeholder="Bags" value={l.bags}
                  onChange={(e) => updateLine(i, { bags: e.target.value })} />
                {chamber && chamber.capacityBags > 0 && Number(l.bags) > chamber.freeBags && (
                  <span className="error">Only {bags(chamber.freeBags)} free</span>
                )}
                {lines.length > 1 && (
                  <button type="button" className="link" onClick={() => setLines(lines.filter((_, j) => j !== i))}>Remove</button>
                )}
              </div>
            )
          })}
          <div className="line-footer">
            <button type="button" className="link" onClick={() => setLines([...lines, { chamberId: '', bags: '' }])}>+ Another chamber</button>
            <strong>Total: {bags(total)} bags</strong>
          </div>
        </fieldset>

        <label>Vehicle number<input value={vehicleNumber} onChange={(e) => setVehicle(e.target.value)} placeholder="LEA-1234" /></label>
        <label>Bag mark<input value={bagMark} onChange={(e) => setBagMark(e.target.value)} placeholder="Marka on the bags" /></label>
        <label className="span-all">Remarks<input value={remarks} onChange={(e) => setRemarks(e.target.value)} /></label>

        {post.isError && <p role="alert" className="error span-all">{post.error.message}</p>}
        <div className="actions span-all">
          <button type="submit" className="primary" disabled={!canSubmit || post.isPending}>
            {post.isPending ? 'Posting…' : `Post pass (${bags(total)} bags)`}
          </button>
        </div>
      </form>
    </section>
  )
}

function CustomerPicker({ value, onChange }: { value: Customer | null; onChange: (c: Customer | null) => void }) {
  const [search, setSearch] = useState('')
  const term = useDebounced(search.trim(), 250)
  const results = useQuery({
    queryKey: ['customers', 'pick', term],
    queryFn: () => api<Paged<Customer>>(`/api/customers?pageSize=8&search=${encodeURIComponent(term)}`),
    enabled: !value && term.length >= 2,
  })
  const items = useMemo(() => results.data?.items ?? [], [results.data])

  if (value)
    return (
      <div className="span-all picked">
        <span className="label">Customer</span>
        <div>
          <strong>{value.name}</strong> <span className="muted">{value.code}{value.fatherName ? ` · s/o ${value.fatherName}` : ''}{value.village ? ` · ${value.village}` : ''}</span>{' '}
          <button type="button" className="link" onClick={() => onChange(null)}>Change</button>
        </div>
      </div>
    )

  return (
    <div className="span-all picker">
      <label>
        Customer
        <input type="search" value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Type name, code, phone or CNIC" />
      </label>
      {items.length > 0 && (
        <ul role="listbox" aria-label="Matching customers">
          {items.map((c) => (
            <li key={c.id}>
              <button type="button" role="option" aria-selected={false} onClick={() => onChange(c)}>
                <strong>{c.name}</strong> <span className="muted">{c.code}{c.fatherName ? ` · s/o ${c.fatherName}` : ''}{c.village ? ` · ${c.village}` : ''}</span>
              </button>
            </li>
          ))}
        </ul>
      )}
      {term.length >= 2 && results.data?.items.length === 0 && (
        <p className="muted">No match. <Link to="/customers">Add the customer</Link> first.</p>
      )}
    </div>
  )
}
