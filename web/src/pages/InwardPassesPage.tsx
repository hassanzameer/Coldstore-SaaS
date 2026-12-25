import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api/client'
import type { InwardPass, Paged } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { useDebounced } from '../lib/useDebounced'
import { bags, when } from '../lib/format'
import { CommodityName, EmptyRow, PageTitle } from '../components/Picture'
import { useT } from '../i18n/useT'

const PAGE_SIZE = 25

export function InwardPassesPage() {
  const { t } = useT()
  const { hasRole } = useAuth()
  const mayCancel = hasRole('Owner', 'Admin', 'Manager')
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
        <PageTitle picture="truck-in">
          <h1>{t('Inward gate passes')}</h1>
          <p className="muted">{t('Bags received at the gate. Each pass creates one lot.')}</p>
        </PageTitle>
        <Link className="button primary" to="/inward/new">{t('New inward pass')}</Link>
      </header>
      <input type="search" className="search" placeholder={t('Search pass number, vehicle or customer')} aria-label="Search passes"
        value={search} onChange={(e) => { setSearch(e.target.value); setPage(1) }} />
      <div className="card table-card">
        <table>
          <thead>
            <tr><th>{t('Pass / lot')}</th><th>{t('Received')}</th><th>{t('Customer')}</th><th>{t('Commodity')}</th><th>{t('Chambers')}</th><th className="num">{t('Bags')}</th><th /></tr>
          </thead>
          <tbody>
            {passes.data?.items.map((p) => <InwardRow key={p.id} pass={p} mayCancel={mayCancel} />)}
            {passes.data?.items.length === 0 && <EmptyRow colSpan={7} picture="truck-in">{t('No passes yet.')}</EmptyRow>}
          </tbody>
        </table>
      </div>
      {pages > 1 && (
        <nav className="pager" aria-label="Pages">
          <button className="secondary" disabled={page <= 1} onClick={() => setPage(page - 1)}>{t('Previous')}</button>
          <span className="muted">Page {page} of {pages}</span>
          <button className="secondary" disabled={page >= pages} onClick={() => setPage(page + 1)}>{t('Next')}</button>
        </nav>
      )}
    </section>
  )
}

function InwardRow({ pass: p, mayCancel }: { pass: InwardPass; mayCancel: boolean }) {
  const { t } = useT()
  const qc = useQueryClient()
  const [cancelling, setCancelling] = useState(false)
  const [reason, setReason] = useState('')
  const cancel = useMutation({
    mutationFn: () => api<InwardPass>(`/api/inward-passes/${p.id}/cancel`, { method: 'POST', body: JSON.stringify({ reason }) }),
    onSuccess: () => {
      setCancelling(false)
      for (const k of ['inward-passes', 'occupancy', 'lots', 'inventory']) qc.invalidateQueries({ queryKey: [k] })
    },
  })
  const cancelled = p.status === 'Cancelled'
  return (
    <>
      <tr className={cancelled ? 'cancelled' : undefined}>
        <td>{p.number}{cancelled && <span className="badge">{t('Cancelled')}</span>}</td>
        <td>{when(p.receivedAt)}</td>
        <td><span className="name-code"><span>{p.customerName}</span><span className="code">{p.customerCode}</span></span></td>
        <td><CommodityName name={p.commodityName} /></td>
        <td>{p.lines.map((l) => `${l.chamberCode}: ${bags(l.bags)}`).join(', ')}</td>
        <td className="num">{bags(p.totalBags)}</td>
        <td className="actions"><Link to={`/print/inward/${p.id}`}>{t('Print')}</Link>{mayCancel && !cancelled && !cancelling && <button className="link" onClick={() => setCancelling(true)}>{t('Cancel')}</button>}</td>
      </tr>
      {cancelling && (
        <tr>
          <td colSpan={7}>
            <form className="inline-form" onSubmit={(e) => { e.preventDefault(); cancel.mutate() }}>
              <input aria-label={`Reason to cancel ${p.number}`} placeholder={t('Reason, e.g. wrong customer selected')} value={reason} onChange={(e) => setReason(e.target.value)} />
              <button type="submit" className="secondary" disabled={reason.trim().length < 5 || cancel.isPending}>{t('Cancel pass and remove {n} bags', { n: bags(p.totalBags) })}</button>
              <button type="button" className="link" onClick={() => setCancelling(false)}>{t('Keep')}</button>
              {cancel.isError && <span className="error">{cancel.error.message}</span>}
            </form>
          </td>
        </tr>
      )}
    </>
  )
}
