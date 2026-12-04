import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { api } from '../api/client'
import type { Chamber, Facility, PlanUsage } from '../api/types'

const typeLabel: Record<Facility['type'], string> = {
  ColdStorage: 'Cold storage',
  DryWarehouse: 'Dry warehouse',
  Mixed: 'Mixed',
}

const fmt = new Intl.NumberFormat('en-PK')

export function FacilitiesPage() {
  const facilities = useQuery({ queryKey: ['facilities'], queryFn: () => api<Facility[]>('/api/facilities') })
  const usage = useQuery({ queryKey: ['subscription'], queryFn: () => api<PlanUsage>('/api/subscription') })

  return (
    <section>
      <header className="page-header">
        <h1>Facilities</h1>
        {usage.data && (
          <p className="muted">
            {usage.data.plan.name} plan · {usage.data.facilities}/{usage.data.plan.maxFacilities} facilities ·{' '}
            {usage.data.chambers}/{usage.data.plan.maxChambers} chambers · {usage.data.users}/{usage.data.plan.maxUsers} users
          </p>
        )}
      </header>

      {facilities.isPending && <p className="muted">Loading…</p>}
      {facilities.isError && <p role="alert" className="error">{facilities.error.message}</p>}
      {facilities.data?.length === 0 && <p className="empty">No facilities yet. An owner or admin can add one.</p>}

      <div className="grid">
        {facilities.data?.map((f) => <FacilityCard key={f.id} facility={f} />)}
      </div>
    </section>
  )
}

function FacilityCard({ facility: f }: { facility: Facility }) {
  const [open, setOpen] = useState(false)
  const chambers = useQuery({
    queryKey: ['chambers', f.id],
    queryFn: () => api<Chamber[]>(`/api/facilities/${f.id}/chambers`),
    enabled: open,
  })

  return (
    <article className="card">
      <div className="card-head">
        <div>
          <h2>{f.name}</h2>
          <p className="muted">
            {f.code} · {typeLabel[f.type]}
            {f.city ? ` · ${f.city}` : ''}
          </p>
        </div>
        {!f.isActive && <span className="badge">Inactive</span>}
      </div>
      <dl className="stats">
        <div>
          <dt>Chambers</dt>
          <dd>{f.chamberCount}</dd>
        </div>
        <div>
          <dt>Capacity (bags)</dt>
          <dd>{fmt.format(f.capacityBags)}</dd>
        </div>
      </dl>
      <button className="link" onClick={() => setOpen((o) => !o)} aria-expanded={open}>
        {open ? 'Hide chambers' : 'Show chambers'}
      </button>
      {open && (
        <table>
          <thead>
            <tr>
              <th>Code</th>
              <th>Name</th>
              <th className="num">Capacity</th>
              <th className="num">Temp °C</th>
            </tr>
          </thead>
          <tbody>
            {chambers.data?.map((c) => (
              <tr key={c.id}>
                <td>{c.code}</td>
                <td>{c.name}</td>
                <td className="num">{fmt.format(c.capacityBags)}</td>
                <td className="num">
                  {c.targetTempMinC ?? '–'} to {c.targetTempMaxC ?? '–'}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </article>
  )
}
