import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import { api } from '../api/client'
import type { Dashboard, FacilityOccupancy, InwardPass, OutwardPass, Paged, Reminder } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { useFacilityScope } from '../components/facilityScopeContext'
import { GettingStarted } from '../components/GettingStarted'
import { Icon, type IconName } from '../components/Icon'
import { MovementChart } from '../components/MovementChart'
import { MONEY_ROLES } from '../components/nav'
import { OccupancyRing } from '../components/OccupancyRing'
import { RemindersList } from '../components/Reminders'
import { useT } from '../i18n/useT'
import { Picture } from '../components/Picture'
import { bags, pct, rs, todayPk, when } from '../lib/format'

/** Paged lists come back as { items }; anything else (an error body, a test stub) counts as empty. */
const itemsOf = <T,>(p: Paged<T> | undefined): T[] => (Array.isArray(p?.items) ? p.items : [])
const level = (p: number | null) => (p == null ? 'none' : p >= 100 ? 'full' : p >= 85 ? 'high' : 'ok')
const TODAY_PAGE = 200

/**
 * The owner's and munshi's first screen. Everything shown comes from the store's own records: /api/dashboard for
 * store-wide totals and money, /api/occupancy for space, and the gate pass lists for today's and recent passes. The cold
 * store chosen in the header narrows space and gate figures; money and the 30-day chart are always store-wide.
 */
export function DashboardPage() {
  const { t, lang } = useT()
  const { hasRole } = useAuth()
  const { facilityId } = useFacilityScope()
  const money = hasRole(...MONEY_ROLES)

  const summary = useQuery({ queryKey: ['dashboard'], queryFn: () => api<Dashboard>('/api/dashboard') })
  const occupancy = useQuery({ queryKey: ['occupancy'], queryFn: () => api<FacilityOccupancy[]>('/api/occupancy') })
  const d = summary.data
  const today = d?.today ?? todayPk()
  const scope = facilityId ? `&facilityId=${facilityId}` : ''

  const inToday = useQuery({
    queryKey: ['inward-passes', 'today', today, facilityId],
    queryFn: () => api<Paged<InwardPass>>(`/api/inward-passes?from=${today}&to=${today}&pageSize=${TODAY_PAGE}${scope}`),
  })
  const outToday = useQuery({
    queryKey: ['outward-passes', 'today', today, facilityId],
    queryFn: () => api<Paged<OutwardPass>>(`/api/outward-passes?from=${today}&to=${today}&pageSize=${TODAY_PAGE}${scope}`),
  })
  const recentIn = useQuery({ queryKey: ['inward-passes', 'recent', facilityId], queryFn: () => api<Paged<InwardPass>>(`/api/inward-passes?pageSize=8${scope}`) })
  const recentOut = useQuery({ queryKey: ['outward-passes', 'recent', facilityId], queryFn: () => api<Paged<OutwardPass>>(`/api/outward-passes?pageSize=8${scope}`) })
  const dueNow = useQuery({ queryKey: ['reminders', 'all', 0], queryFn: () => api<Reminder[]>('/api/reminders?dueWithinDays=0'), enabled: money })
  const dueWeek = useQuery({ queryKey: ['reminders', 'all', 7], queryFn: () => api<Reminder[]>('/api/reminders?dueWithinDays=7'), enabled: money })

  const allFacilities = Array.isArray(occupancy.data) ? occupancy.data : []
  const facilities = facilityId ? allFacilities.filter((f) => f.facilityId === facilityId) : allFacilities
  const scoped = facilityId ? facilities[0] : undefined

  // Space: the chosen cold store, or the whole store from /api/dashboard.
  const stored = scoped ? scoped.occupiedBags : d?.bagsInStore
  const capacity = scoped ? scoped.capacityBags : d?.capacityBags
  const utilisation = scoped ? scoped.percent : d?.occupancyPercent ?? null

  // Gate today. Bags for the whole store come from the stock ledger; for one cold store they are summed from its passes.
  const postedIn = itemsOf(inToday.data).filter((p) => p.status === 'Posted')
  const postedOut = itemsOf(outToday.data).filter((p) => p.status === 'Posted')
  const sum = (xs: { totalBags: number }[]) => xs.reduce((s, p) => s + p.totalBags, 0)
  const inBags = facilityId ? (inToday.data ? sum(postedIn) : undefined) : d?.inwardBagsToday
  const outBags = facilityId ? (outToday.data ? sum(postedOut) : undefined) : d?.outwardBagsToday
  const passCount = (q: typeof inToday | typeof outToday, n: number) => ((q.data?.total ?? 0) > TODAY_PAGE ? `${TODAY_PAGE}+` : String(n))
  const overridden = postedOut.filter((p) => p.duesOverridden)

  const fullChambers = facilities.flatMap((f) => f.chambers.filter((c) => c.capacityBags > 0 && c.freeBags <= 0).map((c) => ({ ...c, facility: f.name })))
  const overdue = (dueNow.data ?? []).filter((r) => r.daysOverdue > 0)
  const dueToday = (dueNow.data ?? []).filter((r) => r.daysOverdue <= 0)
  const upcoming = (dueWeek.data ?? []).filter((r) => r.dueOn > today)
  const owed = (rs_: Reminder[]) => rs_.reduce((s, r) => s + (r.amount ?? r.balance), 0)

  const dateLine = new Intl.DateTimeFormat(lang === 'ur' ? 'ur-PK' : 'en-PK', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC' })
    .format(new Date(`${today}T00:00:00Z`))
  const scopeName = scoped?.name ?? t('All cold stores')

  const recent = [
    ...itemsOf(recentIn.data).map((p) => ({ kind: 'inward' as const, id: p.id, number: p.number, at: p.receivedAt, customer: p.customerName, code: p.customerCode, facility: p.facilityName, bags: p.totalBags, status: p.status, override: false })),
    ...itemsOf(recentOut.data).map((p) => ({ kind: 'outward' as const, id: p.id, number: p.number, at: p.dispatchedAt, customer: p.customerName, code: p.customerCode, facility: p.facilityName, bags: p.totalBags, status: p.status, override: p.duesOverridden })),
  ].sort((a, b) => b.at.localeCompare(a.at)).slice(0, 8)

  return (
    <section className="dashboard">
      {/* A. Header */}
      <header className="page-header row">
        <div>
          <h1>{t('Dashboard')}</h1>
          <p className="muted">{dateLine} · {scopeName}</p>
        </div>
        <div className="actions">
          <Link className="button secondary" to="/outward/new"><Icon name="outward" />{t('New outward pass')}</Link>
          <Link className="button primary" to="/inward/new"><Icon name="inward" />{t('New inward pass')}</Link>
        </div>
      </header>

      {(summary.isPending || occupancy.isPending) && <p className="muted">{t('Loading…')}</p>}
      {hasRole('Owner', 'Admin') && <GettingStarted />}
      {summary.isError && <p role="alert" className="error">{summary.error.message}</p>}

      {/* B. Key operational metrics */}
      {d && (
        <div className="kpi-row">
          <Kpi icon="inventory" tone="violet" label={t('Bags in store')} value={stored == null ? '—' : bags(stored)}
            sub={scoped ? scoped.name : d.reservedBags ? t('{c} customers · {n} bags reserved', { c: bags(d.customersWithStock), n: bags(d.reservedBags) }) : t('{c} customers with stock', { c: bags(d.customersWithStock) })} />
          <Kpi icon="gauge" tone={level(utilisation) === 'full' ? 'red' : level(utilisation) === 'high' ? 'amber' : 'teal'} label={t('Capacity used')} value={pct(utilisation)}
            sub={capacity ? t('{n} bags free of {c}', { n: bags(Math.max(0, capacity - (stored ?? 0))), c: bags(capacity) }) : t('Add chamber capacity under Facilities')}
            meter={utilisation} />
          <Kpi icon="inward" tone="blue" label={t('Inward today')} value={inBags == null ? '—' : bags(inBags)} unit={t('bags')}
            sub={facilityId ? t('{n} passes', { n: passCount(inToday, postedIn.length) })
              : t('{n} passes · {m} this month', { n: passCount(inToday, postedIn.length), m: bags(d.inwardBagsThisMonth) })} to="/inward" />
          <Kpi icon="outward" tone="orange" label={t('Outward today')} value={outBags == null ? '—' : bags(outBags)} unit={t('bags')}
            sub={facilityId ? t('{n} passes', { n: passCount(outToday, postedOut.length) })
              : t('{n} passes · {m} this month', { n: passCount(outToday, postedOut.length), m: bags(d.outwardBagsThisMonth) })} to="/outward" />
        </div>
      )}

      <div className="dash-grid">
        {/* C. Warehouse occupancy */}
        <article className="card occupancy-card span-8" aria-labelledby="occ-title">
          <div className="card-head">
            <div>
              <h2 id="occ-title">{t('Cold store occupancy')}</h2>
              <p className="muted">{t('Space used against capacity, by cold store and chamber.')}</p>
            </div>
            <Link to={facilityId ? `/inventory?facility=${facilityId}` : '/inventory'} className="link-arrow">{t('Inventory')}<Icon name="arrowEnd" /></Link>
          </div>
          {occupancy.isError && <p role="alert" className="error">{occupancy.error.message}</p>}
          {facilities.length === 0 && occupancy.isSuccess && (
            <p className="empty"><Picture name="cold-store" />{t('No cold stores yet.')} <Link to="/facilities">{t('Add your cold store and its chambers')}</Link></p>
          )}
          {facilities.length > 0 && (
            <div className="occ-summary">
              <OccupancyRing percent={utilisation} label={t('Capacity used')} caption={capacity ? t('{a} of {b} bags', { a: bags(stored ?? 0), b: bags(capacity) }) : undefined} />
              <ul className="facility-bars">
                {facilities.map((f) => (
                  <li key={f.facilityId}>
                    <Link to={`/inventory?facility=${f.facilityId}`} className="facility-bar">
                      <span className="facility-bar-head">
                        <strong>{f.name}</strong>
                        <span className="num">{pct(f.percent)}</span>
                      </span>
                      <span className="stackbar" role="meter" aria-valuemin={0} aria-valuemax={100} aria-valuenow={f.percent ?? 0} aria-label={t('{name} occupancy', { name: f.name })}>
                        <span className={`stackbar-fill occ-${level(f.percent)}`} style={{ inlineSize: `${Math.min(f.percent ?? 0, 100)}%` }} />
                      </span>
                      <span className="facility-bar-foot muted">
                        <span><i className="key occupied" />{t('{n} occupied', { n: bags(f.occupiedBags) })}</span>
                        <span><i className="key free" />{t('{n} free', { n: bags(Math.max(0, f.capacityBags - f.occupiedBags)) })}</span>
                        <span>{f.chambers.length === 1 ? t('1 chamber') : t('{n} chambers', { n: f.chambers.length })}</span>
                      </span>
                    </Link>
                  </li>
                ))}
              </ul>
            </div>
          )}
          {facilities.map((f) => f.chambers.length > 0 && (
            <div key={f.facilityId} className="chamber-section">
              <h3>{facilities.length > 1 ? t('Chambers in {name}', { name: f.name }) : t('Chambers')}</h3>
              <ul className="chamber-grid">
                {f.chambers.map((c) => (
                  <li key={c.chamberId}>
                    <Link to={`/inventory?facility=${f.facilityId}`} className={`chamber-tile tile-${level(c.percent)}`}
                      title={`${c.name}: ${t('{a} of {b} bags', { a: bags(c.occupiedBags), b: bags(c.capacityBags) })}`}>
                      <span className="chamber-code">{c.code}</span>
                      <span className="chamber-pct num">{pct(c.percent)}</span>
                      <span className="chamber-meter"><span style={{ inlineSize: `${Math.min(c.percent ?? 0, 100)}%` }} /></span>
                      <span className="chamber-bags muted">{c.capacityBags ? t('{n} free', { n: bags(c.freeBags) }) : t('{n} bags', { n: bags(c.occupiedBags) })}</span>
                    </Link>
                  </li>
                ))}
              </ul>
            </div>
          ))}
        </article>

        {/* D. Today's operations */}
        <article className="card ops-card span-4" aria-labelledby="ops-title">
          <div className="card-head">
            <div>
              <h2 id="ops-title">{t("Today's operations")}</h2>
              <p className="muted">{scoped ? t('Gate activity at {name}', { name: scoped.name }) : t('Gate activity across all cold stores')}</p>
            </div>
          </div>
          <div className="ops-split">
            <Link to="/inward" className="ops-tile in">
              <span className="ops-label"><Icon name="inward" />{t('Inward')}</span>
              <strong className="num">{inBags == null ? '—' : bags(inBags)}</strong>
              <span className="muted">{t('{n} passes', { n: passCount(inToday, postedIn.length) })}</span>
            </Link>
            <Link to="/outward" className="ops-tile out">
              <span className="ops-label"><Icon name="outward" />{t('Outward')}</span>
              <strong className="num">{outBags == null ? '—' : bags(outBags)}</strong>
              <span className="muted">{t('{n} passes', { n: passCount(outToday, postedOut.length) })}</span>
            </Link>
          </div>
          <h3 className="subhead">{t('Needs attention')}</h3>
          <ul className="attention">
            {money && (
              <Attention to="/accounts" icon="clock" tone={overdue.length ? 'bad' : 'ok'} label={t('Overdue payments')}
                value={dueNow.data ? String(overdue.length) : '—'} detail={overdue.length ? rs(owed(overdue)) : undefined} />
            )}
            {money && (
              <Attention to="/accounts" icon="calendar" tone={dueToday.length ? 'warn' : 'ok'} label={t('Payments due today')}
                value={dueNow.data ? String(dueToday.length) : '—'} detail={dueToday.length ? rs(owed(dueToday)) : undefined} />
            )}
            <Attention to="/reservations" icon="lock" tone={d?.reservedBags ? 'info' : 'ok'} label={t('Bags reserved for pickup')}
              value={d ? bags(d.reservedBags) : '—'} />
            <Attention to="/outward" icon="alert" tone={overridden.length ? 'warn' : 'ok'} label={t('Released with dues unpaid today')}
              value={outToday.data ? String(overridden.length) : '—'} detail={overridden.length ? overridden.map((p) => p.number).slice(0, 3).join(', ') : undefined} />
            <Attention to={facilityId ? `/inventory?facility=${facilityId}` : '/inventory'} icon="gauge" tone={fullChambers.length ? 'bad' : 'ok'} label={t('Full chambers')}
              value={occupancy.data ? String(fullChambers.length) : '—'} detail={fullChambers.length ? fullChambers.slice(0, 4).map((c) => c.code).join(', ') : undefined} />
          </ul>
        </article>

        {/* Gate movement trend */}
        {d && (
          <article className={`card ${money && d.receivables != null ? 'span-8' : 'span-12'}`} aria-labelledby="trend-title">
            <div className="card-head">
              <div>
                <h2 id="trend-title">{t('Gate movement')}</h2>
                <p className="muted">{t('Last 30 days')}{facilityId ? ` · ${t('All cold stores')}` : ''}</p>
              </div>
              <Link to="/reports?tab=movements" className="link-arrow">{t('Reports')}<Icon name="arrowEnd" /></Link>
            </div>
            <MovementChart days={d.last30Days} />
          </article>
        )}

        {/* E. Financial overview */}
        {d && d.receivables != null && (
          <article className="card finance-card span-4" aria-labelledby="fin-title">
            <div className="card-head">
              <div>
                <h2 id="fin-title">{t('Financial overview')}</h2>
                <p className="muted">{t('This month')}{facilityId ? ` · ${t('All cold stores')}` : ''}</p>
              </div>
              <Link to="/accounts" className="link-arrow">{t('See accounts')}<Icon name="arrowEnd" /></Link>
            </div>
            <dl className="fin-pair">
              <div><dt>{t('Billed this month')}</dt><dd className="num">{rs(d.billedThisMonth ?? 0)}</dd></div>
              <div><dt>{t('Collected this month')}</dt><dd className="num">{rs(d.collectedThisMonth ?? 0)}</dd></div>
            </dl>
            {(d.billedThisMonth ?? 0) > 0 && (
              <div className="collect-meter">
                <span className="stackbar" role="meter" aria-valuemin={0} aria-valuemax={100}
                  aria-valuenow={Math.round(Math.min(100, ((d.collectedThisMonth ?? 0) / d.billedThisMonth!) * 100))} aria-label={t('Collected against billed')}>
                  <span className="stackbar-fill collected" style={{ inlineSize: `${Math.min(100, ((d.collectedThisMonth ?? 0) / d.billedThisMonth!) * 100)}%` }} />
                </span>
                <span className="muted">{t('{p} of this month’s bills collected', { p: pct(((d.collectedThisMonth ?? 0) / d.billedThisMonth!) * 100) })}</span>
              </div>
            )}
            <div className="fin-owed">
              <span className="muted">{t('Owed to you')}</span>
              <strong className="num">{rs(d.receivables)}</strong>
            </div>
            <ul className="fin-due">
              <li className={overdue.length ? 'bad' : undefined}><span>{t('Overdue')}</span><span className="num">{dueNow.data ? <DueAmount amount={owed(overdue)} n={overdue.length} /> : '—'}</span></li>
              <li><span>{t('Due today')}</span><span className="num">{dueNow.data ? <DueAmount amount={owed(dueToday)} n={dueToday.length} /> : '—'}</span></li>
              <li><span>{t('Due in the next 7 days')}</span><span className="num">{dueWeek.data ? <DueAmount amount={owed(upcoming)} n={upcoming.length} /> : '—'}</span></li>
            </ul>
          </article>
        )}

        {/* F. Recent activity */}
        <article className={`card table-card recent-card ${d?.topDebtors ? 'span-8' : 'span-12'}`} aria-labelledby="recent-title">
          <div className="card-head">
            <div>
              <h2 id="recent-title">{t('Recent gate passes')}</h2>
              <p className="muted">{scopeName}</p>
            </div>
            <div className="card-links">
              <Link to="/inward" className="link-arrow">{t('All inward')}<Icon name="arrowEnd" /></Link>
              <Link to="/outward" className="link-arrow">{t('All outward')}<Icon name="arrowEnd" /></Link>
            </div>
          </div>
          {recent.length === 0 ? (
            <p className="empty"><Picture name="truck-in" />{recentIn.isPending || recentOut.isPending ? t('Loading…') : t('No passes yet.')}</p>
          ) : (
            <table className="recent-table">
              <thead>
                <tr><th>{t('Pass')}</th><th>{t('Customer')}</th><th>{t('Cold store')}</th><th className="num">{t('Bags')}</th><th>{t('Date and time')}</th><th>{t('Status')}</th></tr>
              </thead>
              <tbody>
                {recent.map((r) => (
                  <tr key={`${r.kind}-${r.id}`} className={r.status === 'Cancelled' ? 'cancelled' : undefined}>
                    <td data-label={t('Pass')}>
                      <span className={`kind ${r.kind}`}><Icon name={r.kind} />{r.kind === 'inward' ? t('Inward') : t('Outward')}</span>
                      <Link to={`/print/${r.kind}/${r.id}`} className="pass-no">{r.number}</Link>
                    </td>
                    <td data-label={t('Customer')}><span className="name-code"><span>{r.customer}</span><span className="code">{r.code}</span></span></td>
                    <td data-label={t('Cold store')}>{r.facility}</td>
                    <td data-label={t('Bags')} className={`num ${r.kind === 'outward' ? 'out' : 'in'}`}><bdi dir="ltr">{r.kind === 'outward' ? '−' : '+'}{bags(r.bags)}</bdi></td>
                    <td data-label={t('Date and time')} className="nowrap"><bdi dir="ltr">{when(r.at)}</bdi></td>
                    <td data-label={t('Status')}>
                      {r.status === 'Cancelled' ? <span className="status muted">{t('Cancelled')}</span>
                        : r.override ? <span className="status warn">{t('Dues overridden')}</span>
                        : <span className="status good">{t('Posted')}</span>}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </article>

        {d?.topDebtors && (
          <div className="span-4 stack">
            <article className="card" aria-labelledby="debtors-title">
              <div className="card-head"><h2 id="debtors-title">{t('Largest balances')}</h2><Link to="/accounts" className="link-arrow">{t('All accounts')}<Icon name="arrowEnd" /></Link></div>
              {d.topDebtors.length === 0 ? <p className="muted">{t('Every account is settled.')}</p> : (
                <ol className="debtors">
                  {d.topDebtors.map((c) => (
                    <li key={c.customerId}>
                      <span className="avatar sm" aria-hidden>{c.customerName.slice(0, 1).toUpperCase()}</span>
                      <span className="debtor-name"><Link to={`/customers/${c.customerId}/account`}>{c.customerName}</Link><span className="code">{c.customerCode}</span></span>
                      <strong className="num">{rs(c.balance)}</strong>
                    </li>
                  ))}
                </ol>
              )}
            </article>
            <article className="card" aria-labelledby="collect-title">
              <div className="card-head"><h2 id="collect-title">{t('Money to collect today')}</h2><Link to="/accounts" className="link-arrow">{t('All reminders')}<Icon name="arrowEnd" /></Link></div>
              <RemindersList dueWithinDays={0} limit={5} empty="No payments due today." />
            </article>
          </div>
        )}
      </div>
    </section>
  )
}

function Kpi({ icon, tone, label, value, unit, sub, to, meter }: {
  icon: IconName; tone: 'violet' | 'blue' | 'teal' | 'orange' | 'amber' | 'red'; label: string; value: string; unit?: string; sub: string
  to?: string; meter?: number | null
}) {
  const body = (
    <>
      <span className="kpi-top">
        <span className={`kpi-icon ${tone}`}><Icon name={icon} /></span>
        <span className="kpi-label">{label}</span>
      </span>
      <span className="kpi-value"><strong>{value}</strong>{unit && <span className="kpi-unit">{unit}</span>}</span>
      {meter !== undefined && (
        <span className="kpi-meter"><span className={`occ-${level(meter)}`} style={{ inlineSize: `${Math.min(meter ?? 0, 100)}%` }} /></span>
      )}
      <span className="kpi-sub muted">{sub}</span>
    </>
  )
  return to ? <Link to={to} className={`card kpi tone-${tone}`}>{body}</Link> : <div className={`card kpi tone-${tone}`}>{body}</div>
}

function Attention({ to, icon, tone, label, value, detail }: { to: string; icon: IconName; tone: 'ok' | 'info' | 'warn' | 'bad'; label: string; value: string; detail?: string }) {
  return (
    <li>
      <Link to={to} className={`attention-row ${tone}`}>
        <span className="attention-icon"><Icon name={icon} /></span>
        <span className="attention-text">{label}{detail && <span className="muted">{detail}</span>}</span>
        <strong className="num">{value}</strong>
        <Icon name="chevronEnd" className="attention-chevron" />
      </Link>
    </li>
  )
}

function DueAmount({ amount, n }: { amount: number; n: number }) {
  const { t } = useT()
  return <>{rs(amount)}{n > 0 && <span className="count"> · {t('{n} customers', { n })}</span>}</>
}
