import { useQuery } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { api } from '../api/client'
import type { CustomerPayment } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { QrCode } from '../components/QrCode'
import { bags, date, rupees, when } from '../lib/format'
import { titles, toSlip, type SlipDoc as Doc, type SlipKind } from '../lib/slips'
import { elementToPdf, shareOrDownload } from '../lib/share'

const paths: Record<SlipKind, string> = {
  inward: '/api/inward-passes', outward: '/api/outward-passes', transfer: '/api/ownership-transfers', receipt: '/api/payments', advance: '/api/advances',
}

const back = (k: SlipKind, d: Doc | undefined) =>
  k === 'transfer' ? '/stock/sales' : k === 'receipt' || k === 'advance' ? `/customers/${(d as CustomerPayment | undefined)?.customerId ?? ''}/account` : `/${k}`

/**
 * A printable slip drawn from the posted record. It is a copy of what the system holds, never a second record:
 * the number on it is the record's number, and reprinting shows any later cancellation. The QR code opens the
 * record itself, so a printed copy can be checked against the system.
 */
export function PrintSlipPage() {
  const { kind = 'inward', id = '' } = useParams<{ kind: SlipKind; id: string }>()
  const { user } = useAuth()
  const k: SlipKind = kind in titles ? kind : 'inward'
  const ref = useRef<HTMLElement>(null)
  const [sharing, setSharing] = useState<string | null>(null)
  const doc = useQuery({ queryKey: ['slip', k, id], queryFn: () => api<Doc>(`${paths[k]}/${id}`) })
  if (doc.isPending) return <p className="muted">Loading…</p>
  if (doc.isError) return <p role="alert" className="error">{doc.error.message}</p>
  const s = toSlip(k, doc.data)
  const [en, ur] = s.title ?? titles[k]
  const link = `${window.location.origin}/print/${k}/${id}`

  async function sharePdf() {
    if (!ref.current) return
    setSharing('Preparing PDF…')
    try {
      const pdf = await elementToPdf(ref.current, `${en} ${s.number}`)
      const how = await shareOrDownload(pdf, `${s.number}.pdf`, `${en} ${s.number}`)
      setSharing(how === 'downloaded' ? 'PDF saved. Attach it in WhatsApp.' : null)
    } catch {
      setSharing('Could not make the PDF. Use Print and choose "Save as PDF".')
    }
  }

  return (
    <section className="slip" ref={ref}>
      <div className="no-print actions">
        <button className="primary" onClick={() => window.print()}>Print</button>
        <button className="secondary" onClick={sharePdf} disabled={sharing === 'Preparing PDF…'}>Share PDF (WhatsApp)</button>
        <Link to={back(k, doc.data)}>Back</Link>
        {sharing && <span role="status" className="muted">{sharing}</span>}
      </div>
      <header className="slip-head">
        <div>
          <h1>{user?.tenantName ?? 'ColdStore'}</h1>
          {s.facility && <p className="muted">{s.facility}</p>}
        </div>
        <div className="slip-title">
          <h2>{en}</h2>
          <h2 dir="rtl" lang="ur">{ur}</h2>
        </div>
        <div className="slip-qr">
          <QrCode text={link} label={`QR code for ${s.number}`} />
          <span>{s.number}</span>
        </div>
      </header>
      {s.cancelled && <p className="slip-void">{k === 'receipt' || k === 'advance' ? 'VOID · منسوخ' : 'CANCELLED · منسوخ'}</p>}
      <dl className="slip-fields">
        <div><dt>No. · نمبر</dt><dd><strong>{s.number}</strong></dd></div>
        <div><dt>Date · تاریخ</dt><dd>{s.dateOnly ? date(s.at) : when(s.at)}</dd></div>
        {s.parties.map(([e, u, v]) => <div key={e}><dt>{e} · <span lang="ur">{u}</span></dt><dd><strong>{v}</strong></dd></div>)}
        {s.fields.filter(([, , v]) => v).map(([e, u, v]) => <div key={e}><dt>{e} · <span lang="ur">{u}</span></dt><dd>{v}</dd></div>)}
      </dl>
      {s.amount != null && (
        <p className="slip-amount"><span>Amount · رقم</span><strong>{rupees(s.amount)}</strong></p>
      )}
      {s.lines && (
        <table>
          <thead><tr><th>Lot · لاٹ</th><th>Chamber · چیمبر</th><th className="num">Bags · بوریاں</th></tr></thead>
          <tbody>
            {s.lines.map((l, i) => <tr key={i}><td>{l.lot}</td><td>{l.chamber}</td><td className="num">{bags(l.bags)}</td></tr>)}
          </tbody>
          <tfoot><tr><th colSpan={2}>Total bags · کل بوریاں</th><th className="num">{bags(s.total ?? 0)}</th></tr></tfoot>
        </table>
      )}
      {s.note && <p>{s.note}</p>}
      <div className="slip-signs">
        {s.signs.map((x) => <span key={x}>{x}</span>)}
      </div>
      <p className="muted slip-foot">Printed from record {s.number}. The record in ColdStore is the official copy. Scan the QR code to check it.</p>
    </section>
  )
}
