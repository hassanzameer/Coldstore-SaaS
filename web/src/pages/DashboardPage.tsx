import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import { api } from '../api/client'
import type { FacilityOccupancy } from '../api/types'
import { OccupancyBar } from '../components/OccupancyBar'
import { bags } from '../lib/format'

export function DashboardPage() {
  const occupancy = useQuery({ queryKey: ['occupancy'], queryFn: () => api<FacilityOccupancy[]>('/api/occupancy') })

  return (
    <section>
      <header className="page-header row">
        <div>
          <h1>Occupancy</h1>
          <p className="muted">Bags in storage against chamber capacity.</p>
        </div>
        <Link className="button primary" to="/inward/new">New inward pass</Link>
      </header>
      {occupancy.isPending && <p className="muted">Loading…</p>}
      {occupancy.isError && <p role="alert" className="error">{occupancy.error.message}</p>}
      <div className="grid">
        {occupancy.data?.map((f) => (
          <article key={f.facilityId} className="card">
            <div className="card-head">
              <div>
                <h2>{f.name}</h2>
                <p className="muted">
                  {bags(f.occupiedBags)} of {bags(f.capacityBags)} bags
                </p>
              </div>
              <Link to={`/inventory?facility=${f.facilityId}`} className="link">Inventory</Link>
            </div>
            <OccupancyBar percent={f.percent} label={`${f.name} occupancy`} />
            <table>
              <thead>
                <tr><th>Chamber</th><th className="num">Bags</th><th className="num">Free</th><th style={{ width: '40%' }}>Fill</th></tr>
              </thead>
              <tbody>
                {f.chambers.map((c) => (
                  <tr key={c.chamberId}>
                    <td>{c.code}</td>
                    <td className="num">{bags(c.occupiedBags)}</td>
                    <td className="num">{c.capacityBags ? bags(c.freeBags) : '—'}</td>
                    <td><OccupancyBar percent={c.percent} label={`${c.code} occupancy`} /></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </article>
        ))}
      </div>
    </section>
  )
}
