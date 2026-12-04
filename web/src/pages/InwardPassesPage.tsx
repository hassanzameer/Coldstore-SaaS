import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api/client'
import type { InwardPass, Paged } from '../api/types'
import { useDebounced } from '../lib/useDebounced'
import { bags, when } from '../lib/format'

const PAGE_SIZE = 25

export function InwardPassesPage() {
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const term = useDebounced(search.trim(), 250)
  const passes = useQuery({
    queryKey: ['inward-passes', term, page],
    queryFn: () => api<Paged<InwardPass>>(`/api/inward-passes?page=${page}&pageSize=${PAGE_SIZE}&search=${encodeURIComponent(term)}`),
  })
  const pages = passes.data ? Math.max(1, Math.ceil(passes.data.total / PAGE_SIZE)) : 1

  return (
    <section>
      <header className="page-header row">
        <div>
          <h1>Inward gate passes</h1>
          <p className="muted">Bags received at the gate. Each pass creates one lot.</p>
        </div>
        <Link className="button primary" to="/inward/new">New inward pass</Link>
      </header>
      <input type="search" className="search" placeholder="Search pass number, vehicle or customer" aria-label="Search passes"
        value={search} onChange={(e) => { setSearch(e.target.value); setPage(1) }} />
      <div className="card table-card">
        <table>
          <thead>
            <tr><th>Pass / lot</th><th>Received</th><th>Customer</th><th>Commodity</th><th>Chambers</th><th className="num">Bags</th></tr>
          </thead>
          <tbody>
            {passes.data?.items.map((p) => (
              <tr key={p.id}>
                <td>{p.number}</td>
                <td>{when(p.receivedAt)}</td>
                <td>{p.customerName} <span className="muted">{p.customerCode}</span></td>
                <td>{p.commodityName}</td>
                <td>{p.lines.map((l) => `${l.chamberCode}: ${bags(l.bags)}`).join(', ')}</td>
                <td className="num">{bags(p.totalBags)}</td>
              </tr>
            ))}
            {passes.data?.items.length === 0 && <tr><td colSpan={6} className="muted">No passes yet.</td></tr>}
          </tbody>
        </table>
      </div>
      {pages > 1 && (
        <nav className="pager" aria-label="Pages">
          <button className="secondary" disabled={page <= 1} onClick={() => setPage(page - 1)}>Previous</button>
          <span className="muted">Page {page} of {pages}</span>
          <button className="secondary" disabled={page >= pages} onClick={() => setPage(page + 1)}>Next</button>
        </nav>
      )}
    </section>
  )
}
