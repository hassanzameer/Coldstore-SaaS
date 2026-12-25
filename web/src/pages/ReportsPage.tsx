import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import { api, download } from '../api/client'
import type { FacilityOccupancy, MovementRow, Paged, StockByCustomer, StockMovementType } from '../api/types'
import { useT } from '../i18n/useT'
import { useDebounced } from '../lib/useDebounced'
import { CommodityName, EmptyRow } from '../components/Picture'
import { bags, todayPk, when } from '../lib/format'

const PAGE_SIZE = 50

const typeLabels: Record<StockMovementType, string> = {
  Inward: 'Inward',
  Outward: 'Outward',
  TransferIn: 'Transfer in',
  TransferOut: 'Transfer out',
  Adjustment: 'Adjustment',
  InwardReversal: 'Inward cancelled',
  OutwardReversal: 'Outward cancelled',
}

function query(params: Record<string, string | number | undefined>) {
  const q = new URLSearchParams()
  for (const [k, v] of Object.entries(params)) if (v !== undefined && v !== '') q.set(k, String(v))
  return q.toString()
}

export function ReportsPage() {
  const { t } = useT()
  const [params, setParams] = useSearchParams()
  const tab = params.get('tab') === 'movements' ? 'movements' : 'stock'
  const facilities = useQuery({ queryKey: ['occupancy'], queryFn: () => api<FacilityOccupancy[]>('/api/occupancy') })
  const [facilityId, setFacilityId] = useState('')

  return (
    <section>
      <header className="page-header">
        <h1>{t('Reports')}</h1>
        <p className="muted">{t('Filter, page through and download as CSV for Excel.')}</p>
      </header>
      <div className="row report-bar">
        <div className="tabs" role="tablist">
          <button role="tab" aria-selected={tab === 'stock'} className={tab === 'stock' ? 'tab active' : 'tab'} onClick={() => setParams({})}>
            {t('Stock by customer')}
          </button>
          <button role="tab" aria-selected={tab === 'movements'} className={tab === 'movements' ? 'tab active' : 'tab'}
            onClick={() => setParams({ tab: 'movements' })}>
            {t('Gate movements')}
          </button>
        </div>
        <label className="inline">
          {t('Facility')}
          <select value={facilityId} onChange={(e) => setFacilityId(e.target.value)}>
            <option value="">{t('All facilities')}</option>
            {facilities.data?.map((f) => <option key={f.facilityId} value={f.facilityId}>{f.name}</option>)}
          </select>
        </label>
      </div>
      {tab === 'stock' ? <StockReport facilityId={facilityId} /> : <MovementReport facilityId={facilityId} />}
    </section>
  )
}

function Pager({ page, total, onPage }: { page: number; total: number; onPage: (p: number) => void }) {
  const { t } = useT()
  const pages = Math.max(1, Math.ceil(total / PAGE_SIZE))
  return (
    <nav className="pager" aria-label={t('Pages')}>
      <span className="muted">{t('{n} rows', { n: bags(total) })}</span>
      {pages > 1 && (
        <>
          <button className="secondary" disabled={page <= 1} onClick={() => onPage(page - 1)}>{t('Previous')}</button>
          <span className="muted">{t('Page {a} of {b}', { a: page, b: pages })}</span>
          <button className="secondary" disabled={page >= pages} onClick={() => onPage(page + 1)}>{t('Next')}</button>
        </>
      )}
    </nav>
  )
}

function CsvButton({ path, name }: { path: string; name: string }) {
  const { t } = useT()
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  return (
    <span className="inline-form">
      <button className="secondary" disabled={busy} onClick={async () => {
        setBusy(true)
        setError(null)
        try {
          await download(path, name)
        } catch (e) {
          setError((e as Error).message)
        } finally {
          setBusy(false)
        }
      }}>{busy ? t('Preparing…') : t('Download CSV')}</button>
      {error && <span className="error">{error}</span>}
    </span>
  )
}

function StockReport({ facilityId }: { facilityId: string }) {
  const { t } = useT()
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const term = useDebounced(search.trim(), 250)
  const filters = { facilityId, search: term }
  const data = useQuery({
    queryKey: ['report-stock', filters, page],
    queryFn: () => api<Paged<StockByCustomer>>(`/api/reports/stock?${query({ ...filters, page, pageSize: PAGE_SIZE })}`),
  })
  const shown = data.data?.items ?? []
  const totalBags = shown.reduce((s, r) => s + r.bagsOnHand, 0)

  return (
    <>
      <div className="row filters">
        <input type="search" className="search" placeholder={t('Search customer, code or village')} aria-label={t('Search customers')}
          value={search} onChange={(e) => { setSearch(e.target.value); setPage(1) }} />
        <CsvButton path={`/api/reports/stock.csv?${query(filters)}`} name="stock.csv" />
      </div>
      {data.isError && <p role="alert" className="error">{data.error.message}</p>}
      <div className="card table-card">
        <table>
          <thead>
            <tr><th>{t('Customer')}</th><th>{t('Village')}</th><th>{t('Commodity')}</th><th className="num">{t('Lots')}</th>
              <th className="num">{t('Bags in store')}</th><th className="num">{t('Reserved')}</th></tr>
          </thead>
          <tbody>
            {shown.map((r) => (
              <tr key={`${r.customerId}-${r.commodityName}`}>
                <td><span className="name-code"><span>{r.customerName}</span><span className="code">{r.customerCode}</span></span></td>
                <td>{r.village ?? '—'}</td>
                <td><CommodityName name={r.commodityName} /></td>
                <td className="num">{r.lots}</td>
                <td className="num"><strong>{bags(r.bagsOnHand)}</strong></td>
                <td className="num">{r.bagsReserved ? bags(r.bagsReserved) : '—'}</td>
              </tr>
            ))}
            {data.data && shown.length === 0 && <EmptyRow colSpan={6} picture="sack">{t('No stock matches these filters.')}</EmptyRow>}
          </tbody>
          {shown.length > 1 && (
            <tfoot><tr><th colSpan={4}>{t('Total on this page')}</th><th className="num">{bags(totalBags)}</th><th /></tr></tfoot>
          )}
        </table>
      </div>
      {data.data && <Pager page={page} total={data.data.total} onPage={setPage} />}
    </>
  )
}

function MovementReport({ facilityId }: { facilityId: string }) {
  const { t } = useT()
  const today = todayPk()
  const [from, setFrom] = useState(() => new Date(Date.parse(`${today}T00:00:00Z`) - 29 * 86_400_000).toISOString().slice(0, 10))
  const [to, setTo] = useState(today)
  const [type, setType] = useState('')
  const [page, setPage] = useState(1)
  const filters = { facilityId, from, to, type }
  const data = useQuery({
    queryKey: ['report-movements', filters, page],
    queryFn: () => api<Paged<MovementRow>>(`/api/reports/movements?${query({ ...filters, page, pageSize: PAGE_SIZE })}`),
  })
  const reset = <T,>(set: (v: T) => void) => (v: T) => { set(v); setPage(1) }

  return (
    <>
      <div className="row filters">
        <div className="row-form">
          <label>{t('From')}<input type="date" value={from} max={to || undefined} onChange={(e) => reset(setFrom)(e.target.value)} /></label>
          <label>{t('To')}<input type="date" value={to} min={from || undefined} onChange={(e) => reset(setTo)(e.target.value)} /></label>
          <label>{t('Type')}
            <select value={type} onChange={(e) => reset(setType)(e.target.value)}>
              <option value="">{t('All types')}</option>
              {Object.entries(typeLabels).map(([k, v]) => <option key={k} value={k}>{t(v)}</option>)}
            </select>
          </label>
        </div>
        <CsvButton path={`/api/reports/movements.csv?${query(filters)}`} name="movements.csv" />
      </div>
      {data.isError && <p role="alert" className="error">{data.error.message}</p>}
      <div className="card table-card">
        <table>
          <thead>
            <tr><th>{t('Time')}</th><th>{t('Type')}</th><th>{t('Document')}</th><th>{t('Customer')}</th><th>{t('Chamber')}</th>
              <th>{t('Commodity')}</th><th className="num">{t('Bags')}</th></tr>
          </thead>
          <tbody>
            {data.data?.items.map((m, i) => (
              <tr key={`${m.documentNumber}-${m.chamberCode}-${m.type}-${i}`}>
                <td>{when(m.occurredAt)}</td>
                <td>{t(typeLabels[m.type] ?? m.type)}</td>
                <td>{m.documentNumber} <span className="muted">{t('lot {n}', { n: m.lotNumber })}</span></td>
                <td><span className="name-code"><span>{m.customerName}</span><span className="code">{m.customerCode}</span></span></td>
                <td>{m.facilityCode} · {m.chamberCode}</td>
                <td><CommodityName name={m.commodityName} /></td>
                <td className={m.bags < 0 ? 'num out' : 'num in'}>{m.bags > 0 ? `+${bags(m.bags)}` : `−${bags(-m.bags)}`}</td>
              </tr>
            ))}
            {data.data?.items.length === 0 && <EmptyRow colSpan={7} picture="sack">{t('No movements in this period.')}</EmptyRow>}
          </tbody>
        </table>
      </div>
      {data.data && <Pager page={page} total={data.data.total} onPage={setPage} />}
    </>
  )
}
