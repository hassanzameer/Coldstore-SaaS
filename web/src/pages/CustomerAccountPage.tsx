import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { Link, useParams } from 'react-router-dom'
import { api } from '../api/client'
import type { LedgerEntryType, PaymentMethod, Statement } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { date, newRequestId, rs, todayPk } from '../lib/format'

const methods: { value: PaymentMethod; label: string }[] = [
  { value: 'Cash', label: 'Cash' },
  { value: 'BankTransfer', label: 'Bank transfer' },
  { value: 'Cheque', label: 'Cheque' },
  { value: 'JazzCash', label: 'JazzCash' },
  { value: 'Easypaisa', label: 'Easypaisa' },
]

const voidPath: Partial<Record<LedgerEntryType, string>> = { Payment: 'payments', Advance: 'advances', Invoice: 'invoices' }

export function CustomerAccountPage() {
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
              {s.closingBalance > 0 ? `Owes ${rs(s.closingBalance)}` : s.closingBalance < 0 ? `In credit ${rs(-s.closingBalance)}` : 'Settled'}
            </p>
          )}
        </div>
      </header>

      <div className="two-col">
        <MoneyForm customerId={id!} kind="payment" />
        <MoneyForm customerId={id!} kind="advance" />
      </div>

      <div className="card table-card">
        <table>
          <thead><tr><th>Date</th><th>Document</th><th>Details</th><th className="num">Debit</th><th className="num">Credit</th><th className="num">Balance</th><th /></tr></thead>
          <tbody>
            {s?.lines.map((l) => (
              <tr key={l.id} className={voided.has(l.documentId) ? 'cancelled' : undefined}>
                <td>{date(l.occurredOn)}</td>
                <td>{l.type === 'Invoice' ? <Link to={`/invoices/${l.documentId}`}>{l.documentNumber}</Link> : l.documentNumber}</td>
                <td>{l.description}</td>
                <td className="num">{l.debit ? rs(l.debit) : ''}</td>
                <td className="num">{l.credit ? rs(l.credit) : ''}</td>
                <td className="num">{rs(l.balance)}</td>
                <td>{canVoid && voidPath[l.type] && l.type !== 'Invoice' && !voided.has(l.documentId) && <VoidButton path={voidPath[l.type]!} id={l.documentId} />}</td>
              </tr>
            ))}
            {s?.lines.length === 0 && <tr><td colSpan={7} className="muted">No entries yet.</td></tr>}
          </tbody>
        </table>
      </div>
    </section>
  )
}

function VoidButton({ path, id }: { path: string; id: string }) {
  const qc = useQueryClient()
  const [open, setOpen] = useState(false)
  const [reason, setReason] = useState('')
  const voidIt = useMutation({
    mutationFn: () => api(`/api/${path}/${id}/void`, { method: 'POST', body: JSON.stringify({ reason }) }),
    onSuccess: () => { setOpen(false); for (const k of ['statement', 'receivables', 'dues']) qc.invalidateQueries({ queryKey: [k] }) },
  })
  if (!open) return <button className="link" onClick={() => setOpen(true)}>Void</button>
  return (
    <form className="inline-form" onSubmit={(e) => { e.preventDefault(); voidIt.mutate() }}>
      <input aria-label="Reason to void" placeholder="Reason" value={reason} onChange={(e) => setReason(e.target.value)} />
      <button type="submit" className="secondary" disabled={reason.trim().length < 5 || voidIt.isPending}>Void</button>
      {voidIt.isError && <span className="error">{voidIt.error.message}</span>}
    </form>
  )
}

function MoneyForm({ customerId, kind }: { customerId: string; kind: 'payment' | 'advance' }) {
  const qc = useQueryClient()
  const [amount, setAmount] = useState('')
  const [method, setMethod] = useState<PaymentMethod>('Cash')
  const [on, setOn] = useState(todayPk)
  const [note, setNote] = useState('')
  const [requestId, setRequestId] = useState(newRequestId)
  const [done, setDone] = useState<string | null>(null)
  const isPayment = kind === 'payment'

  const save = useMutation({
    mutationFn: () =>
      api<{ number: string; amount: number }>(isPayment ? '/api/payments' : '/api/advances', {
        method: 'POST',
        headers: { 'Idempotency-Key': requestId },
        body: JSON.stringify(isPayment
          ? { customerId, amount: Number(amount), method, receivedOn: on, reference: note || null }
          : { customerId, amount: Number(amount), method, givenOn: on, notes: note || null }),
      }),
    onSuccess: (r) => {
      setDone(`${r.number}: ${rs(r.amount)} recorded.`)
      setAmount('')
      setNote('')
      setRequestId(newRequestId())
      for (const k of ['statement', 'receivables', 'dues']) qc.invalidateQueries({ queryKey: [k] })
    },
  })

  function submit(e: FormEvent) {
    e.preventDefault()
    setDone(null)
    save.mutate()
  }

  return (
    <form className="card form-grid" onSubmit={submit} aria-label={isPayment ? 'Receive payment' : 'Give advance'}>
      <h2 className="span-all">{isPayment ? 'Receive payment' : 'Give advance'}</h2>
      <label>Amount (Rs)<input type="number" min={1} step="0.01" inputMode="decimal" value={amount} onChange={(e) => setAmount(e.target.value)} /></label>
      <label>
        Method
        <select value={method} onChange={(e) => setMethod(e.target.value as PaymentMethod)}>
          {methods.map((m) => <option key={m.value} value={m.value}>{m.label}</option>)}
        </select>
      </label>
      <label>Date<input type="date" value={on} max={todayPk()} onChange={(e) => setOn(e.target.value)} /></label>
      <label>{isPayment ? 'Reference' : 'Note'}<input value={note} onChange={(e) => setNote(e.target.value)} placeholder={isPayment ? 'Slip or transaction no.' : 'e.g. for fertiliser'} /></label>
      {save.isError && <p role="alert" className="error span-all">{save.error.message}</p>}
      {done && <p role="status" className="span-all">{done}</p>}
      <div className="actions span-all">
        <button type="submit" className="primary" disabled={!(Number(amount) > 0) || save.isPending}>
          {isPayment ? 'Record payment' : 'Record advance'}
        </button>
      </div>
    </form>
  )
}
