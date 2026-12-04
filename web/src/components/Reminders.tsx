import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api/client'
import type { Reminder } from '../api/types'
import { date, rs, todayPk } from '../lib/format'
import { useT } from '../i18n/useT'

const refresh = ['reminders']

/** Open payment reminders, soonest first. With dueWithinDays=0 only those due today or overdue. */
export function RemindersList({ customerId, dueWithinDays, limit, empty }: { customerId?: string; dueWithinDays?: number; limit?: number; empty?: string }) {
  const { t } = useT()
  const params = new URLSearchParams()
  if (customerId) params.set('customerId', customerId)
  if (dueWithinDays !== undefined) params.set('dueWithinDays', String(dueWithinDays))
  const list = useQuery({ queryKey: ['reminders', customerId ?? 'all', dueWithinDays ?? 'any'], queryFn: () => api<Reminder[]>(`/api/reminders?${params}`) })
  const items = (list.data ?? []).slice(0, limit ?? 500)

  if (list.isLoading) return <p className="muted">{t('Loading…')}</p>
  if (items.length === 0) return <p className="muted">{t(empty ?? 'Nothing due.')}</p>
  return (
    <ul className="due-list">
      {items.map((r) => <ReminderRow key={r.id} r={r} showCustomer={!customerId} />)}
      {(list.data?.length ?? 0) > items.length && <li><Link to="/accounts">{t('See all {n}', { n: list.data!.length })}</Link></li>}
    </ul>
  )
}

function ReminderRow({ r, showCustomer }: { r: Reminder; showCustomer: boolean }) {
  const { t } = useT()
  const qc = useQueryClient()
  const [moving, setMoving] = useState(false)
  const [dueOn, setDueOn] = useState(r.dueOn)
  const done = () => { for (const k of refresh) qc.invalidateQueries({ queryKey: [k] }) }
  const close = useMutation({ mutationFn: () => api(`/api/reminders/${r.id}/close`, { method: 'POST', body: JSON.stringify({ outcome: 'Done' }) }), onSuccess: done })
  const move = useMutation({
    mutationFn: () => api(`/api/reminders/${r.id}`, { method: 'PUT', body: JSON.stringify({ dueOn, amount: r.amount, note: r.note }) }),
    onSuccess: () => { setMoving(false); done() },
  })
  const when = r.daysOverdue > 0 ? t('{n} days overdue', { n: r.daysOverdue }) : r.dueOn === todayPk() ? t('Due today') : t('Due {date}', { date: date(r.dueOn) })

  return (
    <li>
      <div>
        {showCustomer && <><Link to={`/customers/${r.customerId}/account`}><strong>{r.customerName}</strong></Link> <span className="muted">{r.customerCode}{r.phone ? ` · ${r.phone}` : ''}</span><br /></>}
        <span className={r.daysOverdue > 0 ? 'error' : undefined}>{when}</span>
        {r.sourceNumber && <span className="muted"> · {r.sourceNumber}</span>}
        {r.note && <span className="muted"> · {r.note}</span>}
      </div>
      <div className="inline-form">
        {r.amount ? <span>{t('{amount} expected', { amount: rs(r.amount) })} ·</span> : null}
        <strong>{t('owes {amount}', { amount: rs(r.balance) })}</strong>
        {moving ? (
          <form className="inline-form" onSubmit={(e) => { e.preventDefault(); move.mutate() }}>
            <input type="date" aria-label="New due date" value={dueOn} onChange={(e) => setDueOn(e.target.value)} />
            <button type="submit" className="secondary" disabled={!dueOn || move.isPending}>{t('Save')}</button>
          </form>
        ) : (
          <>
            <button className="link" onClick={() => setMoving(true)}>{t('Move date')}</button>
            <button className="link" onClick={() => close.mutate()} disabled={close.isPending}>{t('Mark done')}</button>
          </>
        )}
      </div>
    </li>
  )
}

/** Set a date by which the customer should pay. */
export function AddReminder({ customerId }: { customerId: string }) {
  const { t } = useT()
  const qc = useQueryClient()
  const [dueOn, setDueOn] = useState('')
  const [amount, setAmount] = useState('')
  const [note, setNote] = useState('')
  const save = useMutation({
    mutationFn: () => api('/api/reminders', { method: 'POST', body: JSON.stringify({ customerId, dueOn, amount: amount ? Number(amount) : null, note: note || null }) }),
    onSuccess: () => { setDueOn(''); setAmount(''); setNote(''); qc.invalidateQueries({ queryKey: ['reminders'] }) },
  })
  function submit(e: FormEvent) { e.preventDefault(); save.mutate() }
  return (
    <form className="form-grid" onSubmit={submit} aria-label="Add reminder">
      <label>{t('Collect on')}<input type="date" value={dueOn} onChange={(e) => setDueOn(e.target.value)} /></label>
      <label>{t('Amount (Rs)')}<input type="number" min={1} step="0.01" value={amount} onChange={(e) => setAmount(e.target.value)} placeholder={t('Whole balance')} /></label>
      <label>{t('Note')}<input value={note} onChange={(e) => setNote(e.target.value)} placeholder={t('e.g. after selling the crop')} /></label>
      {save.isError && <p role="alert" className="error span-all">{save.error.message}</p>}
      <div className="actions span-all"><button type="submit" className="secondary" disabled={!dueOn || save.isPending}>{t('Add reminder')}</button></div>
    </form>
  )
}
