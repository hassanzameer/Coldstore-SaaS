import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../../api/client'
import type { AdminSummary, AdminTenantRow, Paged, SubscriptionHealth } from '../../api/types'
import { useDebounced } from '../../lib/useDebounced'
import { bags, date, rupees, when } from '../../lib/format'
import { HealthBadge } from './HealthBadge'
import { healthLabels } from './healthLabels'

const PAGE_SIZE = 50

export function AdminTenantsPage() {
  const [search, setSearch] = useState('')
  const [health, setHealth] = useState<SubscriptionHealth | ''>('')
  const [page, setPage] = useState(1)
  const term = useDebounced(search.trim(), 250)
  const summary = useQuery({ queryKey: ['admin-summary'], queryFn: () => api<AdminSummary>('/api/admin/summary') })
  const tenants = useQuery({
    queryKey: ['admin-tenants', term, health, page],
    queryFn: () => api<Paged<AdminTenantRow>>(`/api/admin/tenants?page=${page}&pageSize=${PAGE_SIZE}&search=${encodeURIComponent(term)}${health ? `&health=${health}` : ''}`),
  })
  const s = summary.data
  const pages = tenants.data ? Math.max(1, Math.ceil(tenants.data.total / PAGE_SIZE)) : 1
  const pick = (h: SubscriptionHealth | '') => { setHealth(h); setPage(1) }

  return (
    <section>
      <header className="page-header">
        <h1>Cold stores</h1>
        <p className="muted">Every account on the platform. Accounts that need attention are listed first.</p>
      </header>
      {s && (
        <div className="stats kpis">
          <div className="card stat"><span className="muted">Monthly recurring</span><strong>{rupees(s.monthlyRecurringPkr)}</strong>
            <span className="muted">{s.paidUp + s.overdue} paying accounts</span></div>
          <div className="card stat"><span className="muted">Collected this month</span><strong>{rupees(s.collectedThisMonthPkr)}</strong></div>
          <div className="card stat"><span className="muted">On trial</span><strong>{s.onTrial}</strong>
            <span className="muted">{s.trialsEndingIn7Days} ending within 7 days</span></div>
          <div className="card stat"><span className="muted">Need attention</span><strong>{s.overdue + s.trialEnded}</strong>
            <span className="muted">{s.overdue} overdue · {s.trialEnded} trial ended · {s.suspended} suspended</span></div>
        </div>
      )}
      <div className="row filters">
        <input type="search" className="search" placeholder="Search name, city or phone" aria-label="Search cold stores"
          value={search} onChange={(e) => { setSearch(e.target.value); setPage(1) }} />
        <label className="inline">
          Show
          <select value={health} onChange={(e) => pick(e.target.value as SubscriptionHealth | '')} aria-label="Filter by status">
            <option value="">All accounts{s ? ` (${s.tenants})` : ''}</option>
            {(Object.keys(healthLabels) as SubscriptionHealth[]).map((h) => <option key={h} value={h}>{healthLabels[h]}</option>)}
          </select>
        </label>
      </div>
      {tenants.isError && <p role="alert" className="error">{tenants.error.message}</p>}
      <div className="card table-card">
        <table>
          <thead>
            <tr><th>Cold store</th><th>Status</th><th>Plan</th><th>Trial ends / paid until</th><th className="num">Users</th>
              <th className="num">Bags in store</th><th>Last sign-in</th></tr>
          </thead>
          <tbody>
            {tenants.data?.items.map((t) => (
              <tr key={t.id}>
                <td><Link to={`/admin/tenants/${t.id}`}>{t.name}</Link> <span className="muted">{[t.city, t.phone].filter(Boolean).join(' · ')}</span></td>
                <td><HealthBadge health={t.health} /></td>
                <td>{t.planName} <span className="muted">{rupees(t.planPricePkr)}/mo</span></td>
                <td>{t.status === 'Trial' ? (t.trialEndsAt ? when(t.trialEndsAt) : '—') : t.paidUntil ? date(t.paidUntil) : 'Never paid'}</td>
                <td className="num">{t.users}</td>
                <td className="num">{bags(t.bagsInStore)}</td>
                <td>{t.lastLoginAt ? when(t.lastLoginAt) : 'Never'}</td>
              </tr>
            ))}
            {tenants.data?.items.length === 0 && <tr><td colSpan={7} className="muted">No cold stores match.</td></tr>}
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
