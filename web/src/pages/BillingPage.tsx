import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api/client'
import type { BillingRunResult, InvoiceSummary, Paged } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { date, rs, todayPk } from '../lib/format'
import { useT } from '../i18n/useT'

const months = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December']

export function BillingPage() {
  const { t } = useT()
  const qc = useQueryClient()
  const { hasRole } = useAuth()
  const canRun = hasRole('Owner', 'Admin', 'Accountant')
  const [today] = useState(todayPk)
  const [year, setYear] = useState(Number(today.slice(0, 4)))
  const [month, setMonth] = useState(Number(today.slice(5, 7)))
  const [result, setResult] = useState<BillingRunResult | null>(null)

  const invoices = useQuery({
    queryKey: ['invoices', year, month],
    queryFn: () => api<Paged<InvoiceSummary>>(`/api/invoices?pageSize=200&includeVoid=true&year=${year}&month=${month}`),
  })
  const run = useMutation({
    mutationFn: () => api<BillingRunResult>('/api/billing/runs', { method: 'POST', body: JSON.stringify({ year, month }) }),
    onSuccess: (r) => {
      setResult(r)
      for (const k of ['invoices', 'receivables', 'statement', 'dues']) qc.invalidateQueries({ queryKey: [k] })
    },
  })
  const live = invoices.data?.items.filter((i) => i.status === 'Issued') ?? []

  return (
    <section>
      <header className="page-header row">
        <div>
          <h1>{t('Billing')}</h1>
          <p className="muted">{t('Bill a month: one invoice per customer with new charges. Running it again only adds what is new.')}</p>
        </div>
        <Link className="button secondary" to="/rates">{t('Storage rates')}</Link>
      </header>

      <div className="card row-form">
        <label>{t('Month')}
          <select value={month} onChange={(e) => { setMonth(Number(e.target.value)); setResult(null) }}>
            {months.map((m, i) => <option key={m} value={i + 1}>{t(m)}</option>)}
          </select>
        </label>
        <label>{t('Year')}
          <input type="number" min={2020} max={2100} value={year} onChange={(e) => { setYear(Number(e.target.value)); setResult(null) }} />
        </label>
        {canRun && (
          <button className="primary" disabled={run.isPending} onClick={() => run.mutate()}>
            {run.isPending ? t('Billing…') : t('Bill {month} {year}', { month: t(months[month - 1]), year })}
          </button>
        )}
      </div>

      {run.isError && <p role="alert" className="error">{run.error.message}</p>}
      {result && (
        <div className="card success" role="status">
          <strong>{result.invoicesCreated === 0 ? t('Nothing new to bill.') : t('{n} invoice(s) created, {amount} in total.', { n: result.invoicesCreated, amount: rs(result.totalBilled) })}</strong>
          {result.storageChargesDeferred && <p className="muted">{t('This month has not ended, so per-day and per-month storage will be billed after it ends. Seasonal rent is included.')}</p>}
          {result.lotsWithoutRate.length > 0 && (
            <p className="error">{t('No rate applies to lots {lots}.', { lots: result.lotsWithoutRate.join(', ') })} <Link to="/rates">{t('Add a rate')}</Link> {t('and bill again.')}</p>
          )}
        </div>
      )}

      <div className="card table-card">
        <table>
          <thead><tr><th>{t('Invoice')}</th><th>{t('Customer')}</th><th>{t('Issued')}</th><th className="num">{t('Amount')}</th><th>{t('Status')}</th></tr></thead>
          <tbody>
            {invoices.data?.items.map((i) => (
              <tr key={i.id} className={i.status === 'Void' ? 'cancelled' : undefined}>
                <td><Link to={`/invoices/${i.id}`}>{i.number}</Link></td>
                <td><span className="name-code"><span><Link to={`/customers/${i.customerId}/account`}>{i.customerName}</Link></span><span className="code">{i.customerCode}</span></span></td>
                <td>{date(i.issuedOn)}</td>
                <td className="num">{rs(i.total)}</td>
                <td>{i.status === 'Void' ? t('Void') : t('Issued')}</td>
              </tr>
            ))}
            {invoices.data?.items.length === 0 && <tr><td colSpan={5} className="muted">{t('No invoices for {month} {year}.', { month: t(months[month - 1]), year })}</td></tr>}
          </tbody>
          {live.length > 0 && (
            <tfoot><tr><th colSpan={3}>{t('Total issued')}</th><th className="num">{rs(live.reduce((s, i) => s + i.total, 0))}</th><th /></tr></tfoot>
          )}
        </table>
      </div>
    </section>
  )
}
