import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { Link, useParams } from 'react-router-dom'
import { api } from '../api/client'
import type { LedgerEntryType, PaymentMethod, Statement } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { date, newRequestId, rs, todayPk } from '../lib/format'
import { PaymentMethodSelect } from '../components/PaymentMethod'
import { referenceField } from '../lib/paymentReference'
import { Icon, type IconName } from '../components/Icon'
import { useT } from '../i18n/useT'
import { AddReminder, RemindersList } from '../components/Reminders'


/** A plain icon for each kind of ledger entry, so bills, money in and money out read apart at a glance. */
const entryIcon = (type: LedgerEntryType): IconName =>
  type.startsWith('Invoice') || type === 'TransferRent' ? 'billing'
    : type.startsWith('Payment') ? 'wallet'
    : type.startsWith('Advance') ? 'cash'
    : type.startsWith('Collection') ? 'cheque'
    : type.startsWith('StorePurchase') ? 'stock'
    : 'accounts'

const voidPath: Partial<Record<LedgerEntryType, string>> = { Payment: 'payments', Advance: 'advances', Invoice: 'invoices' }
/** Ledger rows that have a printable receipt or slip. */
const printKind: Partial<Record<LedgerEntryType, string>> = {
  Payment: 'receipt', PaymentVoid: 'receipt', Advance: 'advance', AdvanceVoid: 'advance',
  StorePurchase: 'transfer', StorePurchasePaidOut: 'transfer', StorePurchaseReversal: 'transfer',
}

export function CustomerAccountPage() {
  const { t } = useT()
  const { id } = useParams()
  const { hasRole } = useAuth()
  const canVoid = hasRole('Owner', 'Admin', 'Accountant')
  const statement = useQuery({ queryKey: ['statement', id], queryFn: () => api<Statement>(`/api/customers/${id}/statement`) })
  const s = statement.data
  const voided = new Set(s?.lines.filter((l) => l.type.endsWith('Void')).map((l) => l.documentId))

  return (
    <section>
      <header className="page-header row">
        <div>
          <p><Link to="/accounts">← Accounts</Link></p>
          <h1>{s ? `${s.customerName} · ${s.customerCode}` : 'Account'}</h1>
          {s && (
            <p className={s.closingBalance > 0 ? 'error' : 'muted'}>
              {s.closingBalance > 0 ? t('Owes {amount}', { amount: rs(s.closingBalance) }) : s.closingBalance < 0 ? t('In credit {amount}', { amount: rs(-s.closingBalance) }) : t('Settled')}
            </p>
          )}
        </div>
      </header>

      <div className="two-col">
        <MoneyForm customerId={id!} kind="payment" />
        <MoneyForm customerId={id!} kind="advance" />
      </div>

      <article className="card">
        <h2>{t('Payment reminders')}</h2>
        <RemindersList customerId={id!} empty="No open reminders." />
        <AddReminder customerId={id!} />
      </article>

      <div className="card table-card">
        <table>
          <thead><tr><th>{t('Date')}</th><th>{t('Document')}</th><th>{t('Details')}</th><th className="num">{t('Debit')}</th><th className="num">{t('Credit')}</th><th className="num">{t('Balance')}</th><th /></tr></thead>
          <tbody>
            {s?.lines.map((l) => (
              <tr key={l.id} className={voided.has(l.documentId) ? 'cancelled' : undefined}>
                <td>{date(l.occurredOn)}</td>
                <td className="nowrap"><Icon name={entryIcon(l.type)} className={`entry-icon ${l.credit ? 'credit' : 'debit'}`} />{l.type === 'Invoice' ? <Link to={`/invoices/${l.documentId}`}>{l.documentNumber}</Link>
                  : l.type.startsWith('Collection') ? <Link to={`/collections?search=${l.documentNumber}`}>{l.documentNumber}</Link>
                  : printKind[l.type] ? <Link to={`/print/${printKind[l.type]}/${l.documentId}`} title={t('Print')}>{l.documentNumber}</Link>
                  : l.documentNumber}</td>
                <td>{l.description}</td>
                <td className="num">{l.debit ? rs(l.debit) : ''}</td>
                <td className="num">{l.credit ? rs(l.credit) : ''}</td>
                <td className="num">{rs(l.balance)}</td>
                <td>{canVoid && voidPath[l.type] && l.type !== 'Invoice' && !voided.has(l.documentId) && <VoidButton path={voidPath[l.type]!} id={l.documentId} />}</td>
              </tr>
            ))}
            {s?.lines.length === 0 && <tr><td colSpan={7} className="muted">{t('No entries yet.')}</td></tr>}
          </tbody>
        </table>
      </div>
    </section>
  )
}

function VoidButton({ path, id }: { path: string; id: string }) {
  const { t } = useT()
  const qc = useQueryClient()
  const [open, setOpen] = useState(false)
  const [reason, setReason] = useState('')
  const voidIt = useMutation({
    mutationFn: () => api(`/api/${path}/${id}/void`, { method: 'POST', body: JSON.stringify({ reason }) }),
    onSuccess: () => { setOpen(false); for (const k of ['statement', 'receivables', 'dues']) qc.invalidateQueries({ queryKey: [k] }) },
  })
  if (!open) return <button className="link" onClick={() => setOpen(true)}>{t('Void')}</button>
  return (
    <form className="inline-form" onSubmit={(e) => { e.preventDefault(); voidIt.mutate() }}>
      <input aria-label="Reason to void" placeholder={t('Reason')} value={reason} onChange={(e) => setReason(e.target.value)} />
      <button type="submit" className="secondary" disabled={reason.trim().length < 5 || voidIt.isPending}>{t('Void')}</button>
      {voidIt.isError && <span className="error">{voidIt.error.message}</span>}
    </form>
  )
}

function MoneyForm({ customerId, kind }: { customerId: string; kind: 'payment' | 'advance' }) {
  const { t } = useT()
  const qc = useQueryClient()
  const [amount, setAmount] = useState('')
  const [method, setMethod] = useState<PaymentMethod>('Cash')
  const ref = referenceField(method, { cashSlip: true })
  const [on, setOn] = useState(todayPk)
  const [note, setNote] = useState('')
  const [dueOn, setDueOn] = useState('')
  const [requestId, setRequestId] = useState(newRequestId)
  const [done, setDone] = useState<{ text: string; id: string } | null>(null)
  const isPayment = kind === 'payment'

  const save = useMutation({
    mutationFn: () =>
      api<{ id: string; number: string; amount: number }>(isPayment ? '/api/payments' : '/api/advances', {
        method: 'POST',
        headers: { 'Idempotency-Key': requestId },
        body: JSON.stringify(isPayment
          ? { customerId, amount: Number(amount), method, receivedOn: on, reference: note || null, remainingDueOn: dueOn || null }
          : { customerId, amount: Number(amount), method, givenOn: on, notes: note || null, dueOn: dueOn || null }),
      }),
    onSuccess: (r) => {
      setDone({ text: t('{number}: {amount} recorded.', { number: r.number, amount: rs(r.amount) }), id: r.id })
      setAmount('')
      setNote('')
      setDueOn('')
      setRequestId(newRequestId())
      for (const k of ['statement', 'receivables', 'dues', 'reminders']) qc.invalidateQueries({ queryKey: [k] })
    },
  })

  function submit(e: FormEvent) {
    e.preventDefault()
    setDone(null)
    save.mutate()
  }

  return (
    <form className="card form-grid" onSubmit={submit} aria-label={isPayment ? 'Receive payment' : 'Give advance'}>
      <h2 className="span-all">{t(isPayment ? 'Receive payment' : 'Give advance')}</h2>
      <label>{t('Amount (Rs)')}<input type="number" min={1} step="0.01" inputMode="decimal" value={amount} onChange={(e) => setAmount(e.target.value)} /></label>
      <PaymentMethodSelect value={method} onChange={setMethod} order={['Cash', 'BankTransfer', 'Cheque', 'JazzCash', 'Easypaisa']} />
      <label>{t('Date')}<input type="date" value={on} max={todayPk()} onChange={(e) => setOn(e.target.value)} /></label>
      {isPayment
        ? <label>{t(ref!.label)}<input value={note} onChange={(e) => setNote(e.target.value)} placeholder={t(ref!.placeholder)} /></label>
        : <label>{t('Note')}<input value={note} onChange={(e) => setNote(e.target.value)} placeholder={t('e.g. for fertiliser')} /></label>}
      <label>
        {t(isPayment ? 'Rest due on (optional)' : 'Repay by (optional)')}
        <input type="date" value={dueOn} min={on} onChange={(e) => setDueOn(e.target.value)} />
      </label>
      {save.isError && <p role="alert" className="error span-all">{save.error.message}</p>}
      {done && <p role="status" className="span-all">{done.text} <Link to={`/print/${isPayment ? 'receipt' : 'advance'}/${done.id}`}>{t(isPayment ? 'Print receipt' : 'Print voucher')}</Link></p>}
      <div className="actions span-all">
        <button type="submit" className="primary" disabled={!(Number(amount) > 0) || save.isPending}>
          {t(isPayment ? 'Record payment' : 'Record advance')}
        </button>
      </div>
    </form>
  )
}
