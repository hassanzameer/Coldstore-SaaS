import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { api } from '../api/client'
import type { Collection, Customer, Paged, PaidOutRecovery, PaymentMethod, ShareHandling } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { CustomerPicker } from '../components/CustomerPicker'
import { date, newRequestId, rs, todayPk } from '../lib/format'
import { useT } from '../i18n/useT'

const methods: { value: PaymentMethod; label: string }[] = [
  { value: 'Cheque', label: 'Cheque' },
  { value: 'BankTransfer', label: 'Bank transfer' },
  { value: 'Cash', label: 'Cash' },
  { value: 'JazzCash', label: 'JazzCash' },
  { value: 'Easypaisa', label: 'Easypaisa' },
]

interface ShareRow { key: string; customer: Customer | null; amount: string; handling: ShareHandling; paidOutHow: string }
const blankShare = (): ShareRow => ({ key: newRequestId(), customer: null, amount: '', handling: 'CreditToAccount', paidOutHow: '' })
const invalidate = ['collections', 'statement', 'receivables', 'dues', 'reminders', 'dashboard']

export function CollectionsPage() {
  const { t } = useT()
  const { hasRole } = useAuth()
  const canVoid = hasRole('Owner', 'Admin', 'Accountant')
  const [params] = useSearchParams()
  const [search, setSearch] = useState(params.get('search') ?? '')
  const list = useQuery({
    queryKey: ['collections', search],
    queryFn: () => api<Paged<Collection>>(`/api/collections?pageSize=50${search ? `&search=${encodeURIComponent(search)}` : ''}`),
  })

  return (
    <section>
      <header className="page-header">
        <h1>{t('Cheques and collections')}</h1>
        <p className="muted">{t('One cheque from a buyer, split across the farmers whose stock was bought. Keep each share in their account or pay it out to them.')}</p>
      </header>

      <CollectionForm />

      <div className="toolbar">
        <input type="search" aria-label="Search collections" placeholder={t('Search payer, cheque no. or number')} value={search} onChange={(e) => setSearch(e.target.value)} />
      </div>
      <div className="card table-card">
        <table>
          <thead><tr><th>{t('Number')}</th><th>{t('Date')}</th><th>{t('Payer')}</th><th>{t('Reference')}</th><th>{t('Parties')}</th><th className="num">{t('Kept in accounts')}</th><th className="num">{t('Paid out')}</th><th className="num">{t('Amount')}</th><th /></tr></thead>
          <tbody>
            {list.data?.items.map((c) => (
              <tr key={c.id} className={c.status === 'Void' ? 'cancelled' : undefined}>
                <td>{c.number}{c.status === 'Void' && <span className="muted"> · {t('Void')}</span>}</td>
                <td>{date(c.receivedOn)}</td>
                <td>{c.payerName}</td>
                <td>{c.reference ?? '—'}</td>
                <td>
                  {c.shares.map((s, i) => (
                    <span key={s.customerId}>
                      {i > 0 && ', '}
                      <Link to={`/customers/${s.customerId}/account`}>{s.customerName}</Link>{' '}
                      <span className="muted">{rs(s.amount)}{s.handling === 'PaidOut' ? ` · ${t('paid out')}` : ''}</span>
                    </span>
                  ))}
                </td>
                <td className="num">{rs(c.creditedToAccounts)}</td>
                <td className="num">{rs(c.paidOut)}</td>
                <td className="num"><strong>{rs(c.amount)}</strong></td>
                <td>{canVoid && c.status === 'Posted' && <VoidCollection collection={c} />}</td>
              </tr>
            ))}
            {list.data?.items.length === 0 && <tr><td colSpan={9} className="muted">{t('No collections yet.')}</td></tr>}
          </tbody>
        </table>
      </div>
    </section>
  )
}

function VoidCollection({ collection: c }: { collection: Collection }) {
  const { t } = useT()
  const qc = useQueryClient()
  const [open, setOpen] = useState(false)
  const [reason, setReason] = useState('')
  const [recovery, setRecovery] = useState<PaidOutRecovery | ''>('')
  const needsRecovery = c.paidOut > 0
  const voidIt = useMutation({
    mutationFn: () => api(`/api/collections/${c.id}/void`, { method: 'POST', body: JSON.stringify({ reason, recovery: recovery || null }) }),
    onSuccess: () => { setOpen(false); for (const k of invalidate) qc.invalidateQueries({ queryKey: [k] }) },
  })
  if (!open) return <button className="link" onClick={() => setOpen(true)}>{t('Void')}</button>
  return (
    <form className="stack" onSubmit={(e) => { e.preventDefault(); voidIt.mutate() }}>
      <input aria-label="Reason to void" placeholder={t('e.g. Cheque bounced')} value={reason} onChange={(e) => setReason(e.target.value)} />
      {needsRecovery && (
        <fieldset>
          <legend className="warning">{t('{amount} was already paid out. Who owes it back?', { amount: rs(c.paidOut) })}</legend>
          <label className="check">
            <input type="radio" name={`rec-${c.id}`} checked={recovery === 'FromParties'} onChange={() => setRecovery('FromParties')} />
            {t('The parties who were paid')}
          </label>
          <label className="check">
            <input type="radio" name={`rec-${c.id}`} disabled={!c.payerCustomerId} checked={recovery === 'FromPayer'} onChange={() => setRecovery('FromPayer')} />
            {t('The payer')} {!c.payerCustomerId && <span className="muted">({t('not a customer')})</span>}
          </label>
        </fieldset>
      )}
      <div className="actions">
        <button type="submit" className="secondary" disabled={reason.trim().length < 5 || (needsRecovery && !recovery) || voidIt.isPending}>{t('Void')}</button>
        <button type="button" className="link" onClick={() => setOpen(false)}>{t('Cancel')}</button>
      </div>
      {voidIt.isError && <span role="alert" className="error">{voidIt.error.message}</span>}
    </form>
  )
}

function CollectionForm() {
  const { t } = useT()
  const qc = useQueryClient()
  const [payer, setPayer] = useState('')
  const [amount, setAmount] = useState('')
  const [method, setMethod] = useState<PaymentMethod>('Cheque')
  const [reference, setReference] = useState('')
  const [on, setOn] = useState(todayPk)
  const [notes, setNotes] = useState('')
  const [shares, setShares] = useState<ShareRow[]>([blankShare()])
  const [requestId, setRequestId] = useState(newRequestId)
  const [done, setDone] = useState<Collection | null>(null)

  const total = Number(amount) || 0
  const allocated = shares.reduce((s, r) => s + (Number(r.amount) || 0), 0)
  const left = Math.round((total - allocated) * 100) / 100
  const chosen = shares.map((s) => s.customer?.id).filter(Boolean)
  const duplicate = new Set(chosen).size !== chosen.length
  const ready = payer.trim().length >= 2 && total > 0 && left === 0 && !duplicate && shares.every((s) => s.customer && Number(s.amount) > 0)

  const update = (key: string, patch: Partial<ShareRow>) => setShares(shares.map((s) => (s.key === key ? { ...s, ...patch } : s)))

  const save = useMutation({
    mutationFn: () =>
      api<Collection>('/api/collections', {
        method: 'POST',
        headers: { 'Idempotency-Key': requestId },
        body: JSON.stringify({
          payerName: payer, amount: total, method, receivedOn: on, reference: reference || null, notes: notes || null,
          shares: shares.map((s) => ({ customerId: s.customer!.id, amount: Number(s.amount), handling: s.handling, paidOutHow: s.handling === 'PaidOut' ? s.paidOutHow || null : null })),
        }),
      }),
    onSuccess: (c) => {
      setDone(c)
      setPayer(''); setAmount(''); setReference(''); setNotes(''); setShares([blankShare()])
      setRequestId(newRequestId())
      for (const k of invalidate) qc.invalidateQueries({ queryKey: [k] })
    },
  })

  function submit(e: FormEvent) {
    e.preventDefault()
    setDone(null)
    save.mutate()
  }

  return (
    <form className="card form-grid" onSubmit={submit} aria-label="Record a cheque">
      <h2 className="span-all">{t('Record a cheque')}</h2>
      <label>{t('Received from')}<input value={payer} onChange={(e) => setPayer(e.target.value)} placeholder={t('Buyer or trader')} /></label>
      <label>{t('Amount (Rs)')}<input type="number" min={1} step="0.01" inputMode="decimal" value={amount} onChange={(e) => setAmount(e.target.value)} /></label>
      <label>
        {t('Method')}
        <select value={method} onChange={(e) => setMethod(e.target.value as PaymentMethod)}>
          {methods.map((m) => <option key={m.value} value={m.value}>{t(m.label)}</option>)}
        </select>
      </label>
      <label>{t('Cheque or transaction no.')}<input value={reference} onChange={(e) => setReference(e.target.value)} /></label>
      <label>{t('Date')}<input type="date" value={on} max={todayPk()} onChange={(e) => setOn(e.target.value)} /></label>
      <label>{t('Note')}<input value={notes} onChange={(e) => setNotes(e.target.value)} /></label>

      <fieldset className="span-all lines">
        <legend>{t('Split between parties')}</legend>
        {shares.map((s, i) => (
          <div key={s.key} className="share-row">
            <CustomerPicker value={s.customer} onChange={(c) => update(s.key, { customer: c })} />
            <label>{t('Share (Rs)')}<input aria-label={`Share ${i + 1}`} type="number" min={1} step="0.01" inputMode="decimal" value={s.amount} onChange={(e) => update(s.key, { amount: e.target.value })} /></label>
            <label>
              {t('What to do with it')}
              <select aria-label={`Handling ${i + 1}`} value={s.handling} onChange={(e) => update(s.key, { handling: e.target.value as ShareHandling })}>
                <option value="CreditToAccount">{t('Keep in their account')}</option>
                <option value="PaidOut">{t('Pay out to them')}</option>
              </select>
            </label>
            {s.handling === 'PaidOut'
              ? <label>{t('Paid out how')}<input value={s.paidOutHow} onChange={(e) => update(s.key, { paidOutHow: e.target.value })} placeholder={t('e.g. cash, or cheque no.')} /></label>
              : <span />}
            {shares.length > 1 && <button type="button" className="link danger" onClick={() => setShares(shares.filter((x) => x.key !== s.key))}>{t('Remove')}</button>}
          </div>
        ))}
        <div className="line-footer">
          <button type="button" className="secondary" onClick={() => setShares([...shares, { ...blankShare(), amount: left > 0 ? String(left) : '' }])}>{t('Add a party')}</button>
          <strong className={left !== 0 && total > 0 ? 'error' : undefined}>
            {total === 0 ? '' : left === 0 ? t('Fully split') : left > 0 ? t('{amount} left to split', { amount: rs(left) }) : t('{amount} too much', { amount: rs(-left) })}
          </strong>
        </div>
        {duplicate && <p className="error">{t('Each party can appear only once.')}</p>}
      </fieldset>

      {save.isError && <p role="alert" className="error span-all">{save.error.message}</p>}
      {done && <p role="status" className="span-all">{t('{number} recorded: {kept} kept in accounts, {out} paid out.', { number: done.number, kept: rs(done.creditedToAccounts), out: rs(done.paidOut) })}</p>}
      <div className="actions span-all">
        <button type="submit" className="primary" disabled={!ready || save.isPending}>{t('Record {amount}', { amount: rs(total) })}</button>
      </div>
    </form>
  )
}
