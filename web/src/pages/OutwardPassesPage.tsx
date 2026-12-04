import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api/client'
import type { OutwardPass, Paged } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { bags, when } from '../lib/format'
import { useDebounced } from '../lib/useDebounced'
import { useT } from '../i18n/useT'

const PAGE_SIZE = 25

export function OutwardPassesPage() {
  const { t } = useT()
  const { hasRole } = useAuth()
  const mayCancel = hasRole('Owner', 'Admin', 'Manager')
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const term = useDebounced(search.trim(), 250)
  const passes = useQuery({
    queryKey: ['outward-passes', term, page],
    queryFn: () => api<Paged<OutwardPass>>(`/api/outward-passes?page=${page}&pageSize=${PAGE_SIZE}&search=${encodeURIComponent(term)}`),
  })
  const pages = passes.data ? Math.max(1, Math.ceil(passes.data.total / PAGE_SIZE)) : 1

  return (
    <section>
      <header className="page-header row">
        <div>
          <h1>{t('Outward gate passes')}</h1>
          <p className="muted">{t('Bags released at the gate. Cancelling a pass puts its bags back.')}</p>
        </div>
        <div className="actions">
          <Link className="button secondary" to="/reservations">Reservations</Link>
          <Link className="button primary" to="/outward/new">{t('New outward pass')}</Link>
        </div>
      </header>
      <input type="search" className="search" placeholder="Search pass number, vehicle, collector or customer" aria-label="Search passes"
        value={search} onChange={(e) => { setSearch(e.target.value); setPage(1) }} />
      <div className="card table-card">
        <table>
          <thead>
            <tr><th>Pass</th><th>Dispatched</th><th>Customer</th><th>Lots</th><th>Collected by</th><th className="num">Bags</th><th /></tr>
          </thead>
          <tbody>
            {passes.data?.items.map((p) => <PassRow key={p.id} pass={p} mayCancel={mayCancel} />)}
            {passes.data?.items.length === 0 && <tr><td colSpan={7} className="muted">No outward passes yet.</td></tr>}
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

function PassRow({ pass: p, mayCancel }: { pass: OutwardPass; mayCancel: boolean }) {
  const qc = useQueryClient()
  const [cancelling, setCancelling] = useState(false)
  const [reason, setReason] = useState('')
  const cancel = useMutation({
    mutationFn: () => api<OutwardPass>(`/api/outward-passes/${p.id}/cancel`, { method: 'POST', body: JSON.stringify({ reason }) }),
    onSuccess: () => {
      setCancelling(false)
      for (const k of ['outward-passes', 'occupancy', 'lots', 'inventory']) qc.invalidateQueries({ queryKey: [k] })
    },
  })
  const cancelled = p.status === 'Cancelled'

  return (
    <>
      <tr className={cancelled ? 'cancelled' : undefined}>
        <td>
          {p.number}
          {cancelled && <span className="badge">Cancelled</span>}
          {p.duesOverridden && <span className="badge warn" title={p.duesOverrideReason ?? ''}>Dues override</span>}
        </td>
        <td>{when(p.dispatchedAt)}</td>
        <td>{p.customerName} <span className="muted">{p.customerCode}</span></td>
        <td>{p.lines.map((l) => `${l.lotNumber} ${l.chamberCode}: ${bags(l.bags)}`).join(', ')}</td>
        <td>{p.collectedBy ?? '—'}{p.vehicleNumber ? <span className="muted"> · {p.vehicleNumber}</span> : null}</td>
        <td className="num">{bags(p.totalBags)}</td>
        <td>{mayCancel && !cancelled && !cancelling && <button className="link" onClick={() => setCancelling(true)}>Cancel</button>}</td>
      </tr>
      {cancelling && (
        <tr>
          <td colSpan={7}>
            <form className="inline-form" onSubmit={(e) => { e.preventDefault(); cancel.mutate() }}>
              <input aria-label={`Reason to cancel ${p.number}`} placeholder="Reason, e.g. truck did not arrive" value={reason} onChange={(e) => setReason(e.target.value)} />
              <button type="submit" className="secondary" disabled={reason.trim().length < 5 || cancel.isPending}>Cancel pass and return {bags(p.totalBags)} bags</button>
              <button type="button" className="link" onClick={() => setCancelling(false)}>Keep</button>
              {cancel.isError && <span className="error">{cancel.error.message}</span>}
            </form>
          </td>
        </tr>
      )}
      {cancelled && p.cancelReason && (
        <tr className="cancelled"><td colSpan={7} className="muted">Cancelled {p.cancelledAt ? when(p.cancelledAt) : ''}: {p.cancelReason}</td></tr>
      )}
    </>
  )
}
