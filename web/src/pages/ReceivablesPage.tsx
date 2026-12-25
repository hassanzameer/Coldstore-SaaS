import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import { useState } from 'react'
import { api, download } from '../api/client'
import type { Receivables } from '../api/types'
import { date, rs } from '../lib/format'
import { useT } from '../i18n/useT'
import { RemindersList } from '../components/Reminders'

export function ReceivablesPage() {
  const { t } = useT()
  const data = useQuery({ queryKey: ['receivables'], queryFn: () => api<Receivables>('/api/receivables') })
  const r = data.data
  return (
    <section>
      <header className="page-header row">
        <div>
          <h1>{t('Accounts')}</h1>
          <p className="muted">{t('Who owes what. Payments settle the oldest amounts first; the rest is aged by days outstanding.')}</p>
        </div>
        <ExportButton />
      </header>
      {r && (
        <div className="stats">
          <div className="card stat"><span className="muted">{t('Owed to you')}</span><strong>{rs(r.totalOwedToUs)}</strong></div>
          <div className="card stat"><span className="muted">{t('Customers in credit')}</span><strong>{rs(r.totalCreditBalances)}</strong></div>
        </div>
      )}
      <article className="card">
        <h2>{t('Payment reminders')}</h2>
        <p className="muted">{t('Dates customers promised to pay, soonest first. A reminder drops off once the customer owes nothing.')}</p>
        <RemindersList empty="No open reminders." />
      </article>
      <div className="card table-card">
        <table>
          <thead>
            <tr><th>{t('Customer')}</th><th>{t('Village')}</th><th className="num">{t('Balance')}</th><th className="num">{t('0–30 days')}</th><th className="num">31–60</th><th className="num">61–90</th><th className="num">90+</th><th>{t('Last payment')}</th></tr>
          </thead>
          <tbody>
            {r?.customers.map((c) => (
              <tr key={c.customerId}>
                <td><span className="name-code"><span><Link to={`/customers/${c.customerId}/account`}>{c.customerName}</Link></span><span className="code">{c.customerCode}</span></span></td>
                <td>{c.village ?? '—'}</td>
                <td className="num"><strong>{rs(c.balance)}</strong></td>
                <td className="num">{c.current ? rs(c.current) : '—'}</td>
                <td className="num">{c.days31To60 ? rs(c.days31To60) : '—'}</td>
                <td className="num">{c.days61To90 ? rs(c.days61To90) : '—'}</td>
                <td className="num">{c.over90 ? <span className="error">{rs(c.over90)}</span> : '—'}</td>
                <td>{c.lastPaymentOn ? date(c.lastPaymentOn) : t('Never')}</td>
              </tr>
            ))}
            {r?.customers.length === 0 && <tr><td colSpan={8} className="muted">{t('Every account is settled.')}</td></tr>}
          </tbody>
        </table>
      </div>
    </section>
  )
}

function ExportButton() {
  const { t } = useT()
  const [error, setError] = useState<string | null>(null)
  return (
    <span className="inline-form">
      <button className="secondary" onClick={() => download('/api/reports/receivables.csv', 'receivables.csv').catch((e: Error) => setError(e.message))}>
        {t('Download CSV')}
      </button>
      {error && <span className="error">{error}</span>}
    </span>
  )
}
