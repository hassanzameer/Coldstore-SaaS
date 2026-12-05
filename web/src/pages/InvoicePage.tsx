import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { api } from '../api/client'
import type { Invoice } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { date, rs } from '../lib/format'
import { elementToPdf, shareOrDownload } from '../lib/share'
import { QrCode } from '../components/QrCode'
import { useT } from '../i18n/useT'

export function InvoicePage() {
  const { t } = useT()
  const { id } = useParams()
  const qc = useQueryClient()
  const { user, hasRole } = useAuth()
  const canVoid = hasRole('Owner', 'Admin', 'Accountant')
  const invoice = useQuery({ queryKey: ['invoice', id], queryFn: () => api<Invoice>(`/api/invoices/${id}`) })
  const [voiding, setVoiding] = useState(false)
  const [reason, setReason] = useState('')
  const card = useRef<HTMLDivElement>(null)
  const [sharing, setSharing] = useState<string | null>(null)
  const voidIt = useMutation({
    mutationFn: () => api<Invoice>(`/api/invoices/${id}/void`, { method: 'POST', body: JSON.stringify({ reason }) }),
    onSuccess: () => { setVoiding(false); for (const k of ['invoice', 'invoices', 'receivables', 'statement']) qc.invalidateQueries({ queryKey: [k] }) },
  })
  const i = invoice.data
  if (!i) return <p className="muted">{invoice.isError ? invoice.error.message : 'Loading…'}</p>

  async function sharePdf() {
    if (!card.current || !i) return
    setSharing(t('Preparing PDF…'))
    try {
      const how = await shareOrDownload(await elementToPdf(card.current, `Invoice ${i.number}`), `${i.number}.pdf`, `Invoice ${i.number}`)
      setSharing(how === 'downloaded' ? t('PDF saved. Attach it in WhatsApp.') : null)
    } catch {
      setSharing(t('Could not make the PDF. Use Print and choose "Save as PDF".'))
    }
  }

  return (
    <section className="invoice">
      <header className="page-header row no-print">
        <div><Link to="/billing">← Billing</Link></div>
        <div className="actions">
          <button className="secondary" onClick={() => window.print()}>{t('Print')}</button>
          <button className="secondary" onClick={sharePdf}>{t('Share PDF (WhatsApp)')}</button>
          {sharing && <span role="status" className="muted">{sharing}</span>}
          {canVoid && i.status === 'Issued' && !voiding && <button className="secondary" onClick={() => setVoiding(true)}>{t('Void')}</button>}
        </div>
      </header>
      {voiding && (
        <form className="card inline-form no-print" onSubmit={(e) => { e.preventDefault(); voidIt.mutate() }}>
          <input aria-label="Reason to void" placeholder={t('Reason, e.g. wrong rate used')} value={reason} onChange={(e) => setReason(e.target.value)} />
          <button type="submit" className="secondary" disabled={reason.trim().length < 5 || voidIt.isPending}>{t('Void invoice and credit {amount}', { amount: rs(i.total) })}</button>
          <button type="button" className="link" onClick={() => setVoiding(false)}>{t('Keep')}</button>
          {voidIt.isError && <span className="error">{voidIt.error.message}</span>}
        </form>
      )}
      <div className="card" ref={card}>
        <div className="invoice-head">
          <div>
            <h1>{user?.tenantName}</h1>
            <p className="muted">{t('Storage invoice')}</p>
          </div>
          <div className="right">
            <h2>{i.number}{i.status === 'Void' && <span className="badge">{t('Void')}</span>}</h2>
            <p>Issued {date(i.issuedOn)}<br />Period {date(i.periodStart)} – {date(i.periodEnd)}</p>
            <QrCode text={`${window.location.origin}/invoices/${i.id}`} size={80} label={`QR code for ${i.number}`} />
          </div>
        </div>
        <p><strong>{i.customerName}</strong> <span className="muted">{i.customerCode}{i.customerVillage ? ` · ${i.customerVillage}` : ''}</span></p>
        {i.voidReason && <p className="error">Voided: {i.voidReason}</p>}
        <table>
          <thead><tr><th>{t('Description')}</th><th className="num">{t('Qty')}</th><th className="num">{t('Rate')}</th><th className="num">{t('Amount')}</th></tr></thead>
          <tbody>
            {i.lines.map((l) => (
              <tr key={l.id}>
                <td>{l.description}</td>
                <td className="num">{l.quantity.toLocaleString('en-PK')}</td>
                <td className="num">{rs(l.rate)}</td>
                <td className="num">{rs(l.amount)}</td>
              </tr>
            ))}
          </tbody>
          <tfoot><tr><th colSpan={3}>{t('Total')}</th><th className="num">{rs(i.total)}</th></tr></tfoot>
        </table>
      </div>
    </section>
  )
}
