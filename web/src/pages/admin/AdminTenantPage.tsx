import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { Link, useParams } from 'react-router-dom'
import { api } from '../../api/client'
import type { AdminPlan, AdminTenantDetail, PaymentMethod } from '../../api/types'
import { useAuth } from '../../auth/useAuth'
import { date, newRequestId, rupees, todayPk, when } from '../../lib/format'
import { HealthBadge } from './HealthBadge'
import { referenceField } from '../../lib/paymentReference'
import { PaymentMethodBadge, PaymentMethodSelect } from '../../components/PaymentMethod'


const actionLabels: Record<string, string> = {
  'tenant.suspended': 'Suspended',
  'tenant.reactivated': 'Reactivated',
  'tenant.plan_changed': 'Plan changed',
  'tenant.trial_extended': 'Trial extended',
  'subscription.payment_recorded': 'Payment recorded',
}

export function AdminTenantPage() {
  const { id } = useParams()
  const { can } = useAuth()
  const qc = useQueryClient()
  const key = ['admin-tenant', id]
  const detail = useQuery({ queryKey: key, queryFn: () => api<AdminTenantDetail>(`/api/admin/tenants/${id}`) })
  const plans = useQuery({ queryKey: ['admin-plans'], queryFn: () => api<AdminPlan[]>('/api/admin/plans') })
  const done = (d: AdminTenantDetail) => {
    qc.setQueryData(key, d)
    qc.invalidateQueries({ queryKey: ['admin-tenants'] })
    qc.invalidateQueries({ queryKey: ['admin-summary'] })
  }
  const d = detail.data
  if (detail.isError) return <p role="alert" className="error">{detail.error.message}</p>
  if (!d) return <p className="muted">Loading…</p>
  const t = d.tenant
  const [pay, subscriptions, suspend] = [can('RecordPayments'), can('ManageSubscriptions'), can('SuspendStores')]

  return (
    <section>
      <header className="page-header row">
        <div>
          <p className="muted"><Link to="/">Cold stores</Link></p>
          <h1>{t.name} <HealthBadge health={t.health} /></h1>
          <p className="muted">
            {[t.city, t.phone].filter(Boolean).join(' · ')}{d.ownerName ? ` · Owner: ${d.ownerName}` : ''}{d.ownerEmail ? ` (${d.ownerEmail})` : ''} · joined {when(t.createdAt)}
          </p>
        </div>
      </header>
      {d.suspendedReason && <div className="card warning" role="status"><strong>Suspended:</strong> {d.suspendedReason}</div>}

      <div className="stats kpis">
        <div className="card stat"><span className="muted">Plan</span><strong>{t.planName}</strong><span className="muted">{rupees(t.planPricePkr)} a month</span></div>
        <div className="card stat">
          <span className="muted">{t.status === 'Trial' ? 'Trial ends' : 'Paid until'}</span>
          <strong>{t.status === 'Trial' ? (t.trialEndsAt ? when(t.trialEndsAt) : '—') : t.paidUntil ? date(t.paidUntil) : 'Never paid'}</strong>
        </div>
        {d.usage.map((u) => (
          <div key={u.item} className="card stat">
            <span className="muted">{u.item[0].toUpperCase() + u.item.slice(1)}</span>
            <strong>{u.used} <span className="muted">of {u.max > 0 ? u.max : 'unlimited'}</span></strong>
            {u.max > 0 && u.used > u.max && <span className="error">Over the plan limit</span>}
          </div>
        ))}
      </div>

      {(pay || subscriptions || suspend) && (
        <div className="two-col">
          {pay && <RecordPayment detail={d} onDone={done} />}
          {(subscriptions || suspend) && (
            <article className="card stack">
              <h2>Account</h2>
              {subscriptions && <ChangePlan detail={d} plans={plans.data ?? []} onDone={done} />}
              {subscriptions && t.status === 'Trial' && <ExtendTrial id={t.id} onDone={done} />}
              {suspend && <SuspendOrReactivate detail={d} onDone={done} />}
            </article>
          )}
        </div>
      )}

      <div className="two-col">
        <article className="card">
          <h2>Payments</h2>
          {d.payments.length === 0 ? <p className="muted">No payments recorded yet.</p> : (
            <table>
              <thead><tr><th>Paid on</th><th>Method</th><th>Covers</th><th className="num">Amount</th></tr></thead>
              <tbody>
                {d.payments.map((p) => (
                  <tr key={p.id}>
                    <td>{date(p.paidOn)}{p.reference && <span className="muted"> · {p.reference}</span>}</td>
                    <td><PaymentMethodBadge method={p.method} translate={false} /></td>
                    <td>{date(p.coversFrom)} – {date(p.coversTo)}</td>
                    <td className="num">{rupees(p.amount)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </article>
        <article className="card">
          <h2>History</h2>
          {d.history.length === 0 ? <p className="muted">No changes yet.</p> : (
            <table>
              <tbody>
                {d.history.map((h, i) => (
                  <tr key={i}>
                    <td>{when(h.at)}</td>
                    <td>{actionLabels[h.action] ?? h.action}{h.reason && <span className="muted"> · {h.reason}</span>}</td>
                    <td className="muted">{h.by ?? ''}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </article>
      </div>
    </section>
  )
}

type Done = (d: AdminTenantDetail) => void

function RecordPayment({ detail, onDone }: { detail: AdminTenantDetail; onDone: Done }) {
  const t = detail.tenant
  const [months, setMonths] = useState('1')
  const [amount, setAmount] = useState(String(t.planPricePkr))
  const [paidOn, setPaidOn] = useState(todayPk)
  const [method, setMethod] = useState<PaymentMethod>('BankTransfer')
  const ref = referenceField(method)
  const [reference, setReference] = useState('')
  const [requestId, setRequestId] = useState(newRequestId)
  const pay = useMutation({
    mutationFn: () => api<AdminTenantDetail>(`/api/admin/tenants/${t.id}/payments`, {
      method: 'POST',
      headers: { 'Idempotency-Key': requestId },
      body: JSON.stringify({ amount: Number(amount), paidOn, method, months: Number(months), reference: (ref && reference) || null }),
    }),
    onSuccess: (d) => { onDone(d); setReference(''); setRequestId(newRequestId()) },
  })
  const submit = (e: FormEvent) => { e.preventDefault(); pay.mutate() }
  const setM = (v: string) => { setMonths(v); setAmount(String(t.planPricePkr * (Number(v) || 1))) }
  return (
    <form className="card stack" onSubmit={submit} aria-label="Record subscription payment">
      <h2>Record a payment</h2>
      <p className="muted">Months are added after the current paid-up date, or from today if the account has lapsed.</p>
      <div className="form-grid">
        <label>Months<select value={months} onChange={(e) => setM(e.target.value)}>
          {[1, 2, 3, 6, 12].map((m) => <option key={m} value={m}>{m}</option>)}
        </select></label>
        <label>Amount (Rs)<input type="number" min={1} inputMode="numeric" required value={amount} onChange={(e) => setAmount(e.target.value)} /></label>
        <label>Paid on<input type="date" required max={todayPk()} value={paidOn} onChange={(e) => setPaidOn(e.target.value)} /></label>
        <PaymentMethodSelect value={method} onChange={setMethod} translate={false} order={['BankTransfer', 'JazzCash', 'Easypaisa', 'Cheque', 'Cash']} />
        {ref && <label className="span-all">{ref.label}<input value={reference} onChange={(e) => setReference(e.target.value)} placeholder={ref.placeholder} /></label>}
      </div>
      {pay.isError && <p role="alert" className="error">{pay.error.message}</p>}
      {pay.isSuccess && <p role="status" className="muted">Payment recorded.</p>}
      <div className="actions"><button type="submit" className="primary" disabled={pay.isPending || !(Number(amount) > 0)}>Record {rupees(Number(amount) || 0)}</button></div>
    </form>
  )
}

function ChangePlan({ detail, plans, onDone }: { detail: AdminTenantDetail; plans: AdminPlan[]; onDone: Done }) {
  const [planId, setPlanId] = useState(detail.tenant.planId)
  const change = useMutation({
    mutationFn: () => api<AdminTenantDetail>(`/api/admin/tenants/${detail.tenant.id}/plan`, { method: 'PUT', body: JSON.stringify({ planId }) }),
    onSuccess: onDone,
  })
  return (
    <form className="row-form" onSubmit={(e) => { e.preventDefault(); change.mutate() }}>
      <label>Plan
        <select value={planId} onChange={(e) => setPlanId(e.target.value)}>
          {plans.filter((p) => p.isActive || p.id === detail.tenant.planId).map((p) =>
            <option key={p.id} value={p.id}>{p.name} · {rupees(p.monthlyPricePkr)}/mo</option>)}
        </select>
      </label>
      <button type="submit" className="secondary" disabled={planId === detail.tenant.planId || change.isPending}>Change plan</button>
      {change.isError && <span className="error">{change.error.message}</span>}
    </form>
  )
}

function ExtendTrial({ id, onDone }: { id: string; onDone: Done }) {
  const [days, setDays] = useState('14')
  const extend = useMutation({
    mutationFn: () => api<AdminTenantDetail>(`/api/admin/tenants/${id}/extend-trial`, { method: 'POST', body: JSON.stringify({ days: Number(days) }) }),
    onSuccess: onDone,
  })
  return (
    <form className="row-form" onSubmit={(e) => { e.preventDefault(); extend.mutate() }}>
      <label>Extend trial by<select value={days} onChange={(e) => setDays(e.target.value)}>
        {[7, 14, 30].map((d) => <option key={d} value={d}>{d} days</option>)}
      </select></label>
      <button type="submit" className="secondary" disabled={extend.isPending}>Extend trial</button>
      {extend.isError && <span className="error">{extend.error.message}</span>}
    </form>
  )
}

function SuspendOrReactivate({ detail, onDone }: { detail: AdminTenantDetail; onDone: Done }) {
  const [reason, setReason] = useState('')
  const [open, setOpen] = useState(false)
  const t = detail.tenant
  const suspended = t.status === 'Suspended' || t.status === 'Cancelled'
  const act = useMutation({
    mutationFn: () => api<AdminTenantDetail>(`/api/admin/tenants/${t.id}/${suspended ? 'reactivate' : 'suspend'}`, {
      method: 'POST', body: suspended ? undefined : JSON.stringify({ reason }),
    }),
    onSuccess: (d) => { setOpen(false); setReason(''); onDone(d) },
  })
  if (suspended)
    return (
      <div className="row-form">
        <button className="primary" onClick={() => act.mutate()} disabled={act.isPending}>Reactivate account</button>
        {act.isError && <span className="error">{act.error.message}</span>}
      </div>
    )
  if (!open) return <div><button className="link danger" onClick={() => setOpen(true)}>Suspend account…</button></div>
  return (
    <form className="inline-form" onSubmit={(e) => { e.preventDefault(); act.mutate() }}>
      <input aria-label="Reason to suspend" placeholder="Reason, e.g. unpaid for 2 months" value={reason} onChange={(e) => setReason(e.target.value)} />
      <button type="submit" className="secondary" disabled={reason.trim().length < 5 || act.isPending}>Suspend: all its users are signed out</button>
      <button type="button" className="link" onClick={() => setOpen(false)}>Keep active</button>
      {act.isError && <span className="error">{act.error.message}</span>}
    </form>
  )
}
