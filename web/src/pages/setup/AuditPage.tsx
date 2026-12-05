import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { api } from '../../api/client'
import type { AuditEntry, Paged } from '../../api/types'
import { when } from '../../lib/format'
import { useT } from '../../i18n/useT'

const groups: { value: string; label: string }[] = [
  { value: '', label: 'Everything' },
  { value: 'outward.dues_override', label: 'Dues overrides' },
  { value: 'outward.', label: 'Outward cancellations and overrides' },
  { value: 'inward.', label: 'Inward cancellations' },
  { value: 'transfer.', label: 'In-store sales' },
  { value: 'stock.', label: 'Stock count corrections' },
  { value: 'collection.', label: 'Cheque voids' },
  { value: 'user.', label: 'Staff changes' },
]

/** Plain-language summary of the JSON facts stored with each entry. */
function facts(data: string | null) {
  if (!data) return ''
  try {
    return Object.entries(JSON.parse(data) as Record<string, unknown>)
      .filter(([, v]) => v !== null && v !== undefined && v !== '')
      .map(([k, v]) => `${k}: ${String(v)}`).join(' · ')
  } catch {
    return data
  }
}

export function AuditPage() {
  const { t } = useT()
  const [action, setAction] = useState('')
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const [page, setPage] = useState(1)
  const q = new URLSearchParams({ page: String(page), pageSize: '50' })
  if (action) q.set('action', action)
  if (from) q.set('from', from)
  if (to) q.set('to', to)
  const list = useQuery({ queryKey: ['audit', q.toString()], queryFn: () => api<Paged<AuditEntry>>(`/api/audit?${q}`) })

  return (
    <div className="stack">
      <div className="filters">
        <label>{t('Show')}
          <select value={action} onChange={(e) => { setAction(e.target.value); setPage(1) }}>
            {groups.map((g) => <option key={g.value} value={g.value}>{t(g.label)}</option>)}
          </select>
        </label>
        <label>{t('From')}<input type="date" value={from} onChange={(e) => { setFrom(e.target.value); setPage(1) }} /></label>
        <label>{t('To')}<input type="date" value={to} onChange={(e) => { setTo(e.target.value); setPage(1) }} /></label>
      </div>
      <div className="card table-card">
        {list.isError && <p role="alert" className="error">{list.error.message}</p>}
        <table>
          <thead><tr><th>{t('When')}</th><th>{t('Who')}</th><th>{t('What')}</th><th>{t('Reason')}</th><th>{t('Details')}</th></tr></thead>
          <tbody>
            {list.data?.items.map((a) => (
              <tr key={a.id}>
                <td>{when(a.at)}</td>
                <td>{a.userName ?? '—'}</td>
                <td><code>{a.action}</code></td>
                <td>{a.reason ?? '—'}</td>
                <td className="muted">{facts(a.data)}</td>
              </tr>
            ))}
            {list.data?.items.length === 0 && <tr><td colSpan={5} className="muted">{t('Nothing recorded for this filter.')}</td></tr>}
          </tbody>
        </table>
        {list.data && list.data.total > list.data.pageSize && (
          <div className="pager">
            <button className="secondary" disabled={page <= 1} onClick={() => setPage(page - 1)}>{t('Previous')}</button>
            <span className="muted">{t('Page {page}', { page })}</span>
            <button className="secondary" disabled={page * list.data.pageSize >= list.data.total} onClick={() => setPage(page + 1)}>{t('Next')}</button>
          </div>
        )}
      </div>
    </div>
  )
}
