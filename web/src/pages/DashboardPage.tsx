import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import { api } from '../api/client'
import type { Dashboard, FacilityOccupancy } from '../api/types'
import { MovementChart } from '../components/MovementChart'
import { OccupancyBar } from '../components/OccupancyBar'
import { useT } from '../i18n/useT'
import { bags, pct, rs } from '../lib/format'
import { RemindersList } from '../components/Reminders'
import { GettingStarted } from '../components/GettingStarted'
import { useAuth } from '../auth/useAuth'

export function DashboardPage() {
  const { t } = useT()
  const { hasRole } = useAuth()
  const summary = useQuery({ queryKey: ['dashboard'], queryFn: () => api<Dashboard>('/api/dashboard') })
  const occupancy = useQuery({ queryKey: ['occupancy'], queryFn: () => api<FacilityOccupancy[]>('/api/occupancy') })
  const d = summary.data

  return (
    <section>
      <header className="page-header row">
        <div>
          <h1>{t('Dashboard')}</h1>
          <p className="muted">{d?.receivables == null ? t('Stock and gate activity at a glance.') : t('Stock, gate activity and money at a glance.')}</p>
        </div>
        <div className="actions">
          <Link className="button secondary" to="/outward/new">{t('New outward pass')}</Link>
          <Link className="button primary" to="/inward/new">{t('New inward pass')}</Link>
        </div>
      </header>
      {(summary.isPending || occupancy.isPending) && <p className="muted">{t('Loading…')}</p>}
      {hasRole('Owner', 'Admin') && <GettingStarted />}
      {summary.isError && <p role="alert" className="error">{summary.error.message}</p>}

      {d && (
        <>
          <div className="stats kpis">
            <div className="card stat">
              <span className="muted">{t('Bags in store')}</span>
              <strong>{bags(d.bagsInStore)}</strong>
              <span className="muted">{d.capacityBags ? t('{p} of {n} capacity', { p: pct(d.occupancyPercent), n: bags(d.capacityBags) }) : ' '}</span>
            </div>
            <div className="card stat">
              <span className="muted">{t('Today')}</span>
              <strong>{t('{a} in · {b} out', { a: bags(d.inwardBagsToday), b: bags(d.outwardBagsToday) })}</strong>
              <span className="muted">{t('bags at the gate')}</span>
            </div>
            <div className="card stat">
              <span className="muted">{t('This month')}</span>
              <strong>{t('{a} in · {b} out', { a: bags(d.inwardBagsThisMonth), b: bags(d.outwardBagsThisMonth) })}</strong>
              <span className="muted">{t('bags at the gate')}</span>
            </div>
            <div className="card stat">
              <span className="muted">{t('Customers with stock')}</span>
              <strong>{bags(d.customersWithStock)}</strong>
              <span className="muted">{d.reservedBags ? t('{n} bags reserved', { n: bags(d.reservedBags) }) : t('No bags reserved')}</span>
            </div>
          </div>
          {d.receivables != null && (
            <div className="stats kpis">
              <div className="card stat"><span className="muted">{t('Billed this month')}</span><strong>{rs(d.billedThisMonth ?? 0)}</strong></div>
              <div className="card stat"><span className="muted">{t('Collected this month')}</span><strong>{rs(d.collectedThisMonth ?? 0)}</strong></div>
              <div className="card stat"><span className="muted">{t('Owed to you')}</span><strong>{rs(d.receivables)}</strong>
                <Link to="/accounts" className="link">{t('See accounts')}</Link></div>
            </div>
          )}

          <div className="two-col dash">
            <article className="card">
              <h2>{t('Last 30 days')}</h2>
              <MovementChart days={d.last30Days} />
            </article>
            {d.topDebtors && (
              <article className="card">
                <div className="card-head"><h2>{t('Largest balances')}</h2><Link to="/accounts" className="link">{t('All accounts')}</Link></div>
                {d.topDebtors.length === 0 ? <p className="muted">{t('Every account is settled.')}</p> : (
                  <table>
                    <tbody>
                      {d.topDebtors.map((c) => (
                        <tr key={c.customerId}>
                          <td><Link to={`/customers/${c.customerId}/account`}>{c.customerName}</Link> <span className="muted">{c.customerCode}</span></td>
                          <td className="num"><strong>{rs(c.balance)}</strong></td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                )}
              </article>
            )}
          </div>
          {d.topDebtors && (
            <article className="card">
              <div className="card-head"><h2>{t('Money to collect today')}</h2><Link to="/accounts" className="link">{t('All reminders')}</Link></div>
              <RemindersList dueWithinDays={0} limit={5} empty="No payments due today." />
            </article>
          )}
        </>
      )}

      <h2 className="section-title">{t('Occupancy')}</h2>
      {occupancy.isError && <p role="alert" className="error">{occupancy.error.message}</p>}
      <div className="grid">
        {occupancy.data?.map((f) => (
          <article key={f.facilityId} className="card">
            <div className="card-head">
              <div>
                <h2>{f.name}</h2>
                <p className="muted">{t('{a} of {b} bags', { a: bags(f.occupiedBags), b: bags(f.capacityBags) })}</p>
              </div>
              <Link to={`/inventory?facility=${f.facilityId}`} className="link">{t('Inventory')}</Link>
            </div>
            <OccupancyBar percent={f.percent} label={`${f.name} occupancy`} />
            <table>
              <thead>
                <tr><th>{t('Chamber')}</th><th className="num">{t('Bags')}</th><th className="num">{t('Free')}</th><th style={{ width: '40%' }}>{t('Fill')}</th></tr>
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
