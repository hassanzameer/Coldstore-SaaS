import { useQuery } from '@tanstack/react-query'
import { Link, useParams } from 'react-router-dom'
import { api } from '../api/client'
import type { InwardPass, OutwardPass, OwnershipTransfer } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { bags, maskCnic, rupees, when } from '../lib/format'

type Kind = 'inward' | 'outward' | 'transfer'

const titles: Record<Kind, [string, string]> = {
  inward: ['Inward gate pass', 'آمد گیٹ پاس'],
  outward: ['Outward gate pass', 'روانگی گیٹ پاس'],
  transfer: ['In-store sale slip', 'اسٹور کے اندر فروخت کی پرچی'],
}

interface Slip {
  number: string
  at: string
  status: 'Posted' | 'Cancelled'
  facility: string
  parties: [string, string, string][]
  fields: [string, string, string | null][]
  lines: { lot: string; chamber: string; bags: number }[]
  total: number
  note?: string
}

function toSlip(kind: Kind, d: InwardPass | OutwardPass | OwnershipTransfer): Slip {
  if (kind === 'inward') {
    const p = d as InwardPass
    return {
      number: p.number, at: p.receivedAt, status: p.status, facility: p.facilityName,
      parties: [['Customer', 'مالک', `${p.customerName} (${p.customerCode})`]],
      fields: [['Commodity', 'جنس', p.commodityName], ['Season', 'سیزن', p.seasonName], ['Lot no.', 'لاٹ نمبر', p.number],
        ['Bag mark', 'بوری کا نشان', p.bagMark], ['Vehicle', 'گاڑی نمبر', p.vehicleNumber], ['Remarks', 'تفصیل', p.remarks]],
      lines: p.lines.map((l) => ({ lot: p.number, chamber: l.chamberCode, bags: l.bags })), total: p.totalBags,
    }
  }
  if (kind === 'outward') {
    const p = d as OutwardPass
    return {
      number: p.number, at: p.dispatchedAt, status: p.status, facility: p.facilityName,
      parties: [['Owner of the bags', 'مالک', `${p.customerName} (${p.customerCode})`]],
      fields: [['Collected by', 'وصول کنندہ', p.collectedBy], ['CNIC', 'شناختی کارڈ', maskCnic(p.collectorCnic)], ['Vehicle', 'گاڑی نمبر', p.vehicleNumber],
        ['Truck load', 'ٹرک لوڈ', p.truckLoadNumber ?? null], ['Remarks', 'تفصیل', p.remarks],
        ['Season rent on these bags', 'ان بوریوں کا سیزن کرایہ', p.seasonRentAtIssue ? rupees(p.seasonRentAtIssue) : null],
        ['Dues override', 'بقایا کے باوجود اجازت', p.duesOverridden ? `${rupees(p.duesAtIssue)}: ${p.duesOverrideReason ?? ''}` : null]],
      lines: p.lines.map((l) => ({ lot: l.lotNumber, chamber: l.chamberCode, bags: l.bags })), total: p.totalBags,
    }
  }
  const x = d as OwnershipTransfer
  return {
    number: x.number, at: x.transferredAt, status: x.status, facility: x.facilityName,
    parties: [['Seller', 'فروخت کنندہ', `${x.fromCustomerName} (${x.fromCustomerCode})`], ['Buyer', 'خریدار', `${x.toCustomerName} (${x.toCustomerCode})`]],
    fields: [['Season rent paid by', 'سیزن کا کرایہ', x.rentPaidBy === 'Buyer' ? 'Buyer, when bags go out' : 'Seller'],
      ['Agreed price', 'طے شدہ قیمت', x.agreedPrice != null ? rupees(x.agreedPrice) : null], ['Remarks', 'تفصیل', x.remarks],
      ['Season rent on these bags', 'ان بوریوں کا سیزن کرایہ', x.seasonRentAtIssue ? rupees(x.seasonRentAtIssue) : null]],
    lines: x.lines.map((l) => ({ lot: `${l.fromLotNumber} → ${l.toLotNumber}`, chamber: l.chamberCode, bags: l.bags })), total: x.totalBags,
    note: 'Bags stay in the same chamber. The buyer quotes the new lot number to take them out.',
  }
}

const paths: Record<Kind, string> = { inward: '/api/inward-passes', outward: '/api/outward-passes', transfer: '/api/ownership-transfers' }

/**
 * A printable slip drawn from the posted record. It is a copy of what the system holds, never a second record:
 * the number on it is the record's number, and reprinting shows any later cancellation.
 */
export function PrintSlipPage() {
  const { kind = 'inward', id = '' } = useParams<{ kind: Kind; id: string }>()
  const { user } = useAuth()
  const k: Kind = kind in titles ? kind : 'inward'
  const doc = useQuery({ queryKey: ['slip', k, id], queryFn: () => api<InwardPass | OutwardPass | OwnershipTransfer>(`${paths[k]}/${id}`) })
  if (doc.isPending) return <p className="muted">Loading…</p>
  if (doc.isError) return <p role="alert" className="error">{doc.error.message}</p>
  const s = toSlip(k, doc.data)
  const [en, ur] = titles[k]
  return (
    <section className="slip">
      <div className="no-print actions">
        <button onClick={() => window.print()}>Print</button>
        <Link to={k === 'transfer' ? '/stock/sales' : `/${k}`}>Back</Link>
      </div>
      <header className="slip-head">
        <div>
          <h1>{user?.tenantName ?? 'ColdStore'}</h1>
          <p className="muted">{s.facility}</p>
        </div>
        <div className="slip-title">
          <h2>{en}</h2>
          <h2 dir="rtl" lang="ur">{ur}</h2>
        </div>
      </header>
      {s.status === 'Cancelled' && <p className="slip-void">CANCELLED · منسوخ</p>}
      <dl className="slip-fields">
        <div><dt>No. · نمبر</dt><dd><strong>{s.number}</strong></dd></div>
        <div><dt>Date and time · تاریخ</dt><dd>{when(s.at)}</dd></div>
        {s.parties.map(([e, u, v]) => <div key={e}><dt>{e} · <span lang="ur">{u}</span></dt><dd><strong>{v}</strong></dd></div>)}
        {s.fields.filter(([, , v]) => v).map(([e, u, v]) => <div key={e}><dt>{e} · <span lang="ur">{u}</span></dt><dd>{v}</dd></div>)}
      </dl>
      <table>
        <thead><tr><th>Lot · لاٹ</th><th>Chamber · چیمبر</th><th className="num">Bags · بوریاں</th></tr></thead>
        <tbody>
          {s.lines.map((l, i) => <tr key={i}><td>{l.lot}</td><td>{l.chamber}</td><td className="num">{bags(l.bags)}</td></tr>)}
        </tbody>
        <tfoot><tr><th colSpan={2}>Total bags · کل بوریاں</th><th className="num">{bags(s.total)}</th></tr></tfoot>
      </table>
      {s.note && <p>{s.note}</p>}
      <div className="slip-signs">
        <span>Munshi · منشی</span>
        <span>{k === 'transfer' ? 'Seller · فروخت کنندہ' : 'Customer / driver · مالک / ڈرائیور'}</span>
        {k === 'transfer' && <span>Buyer · خریدار</span>}
      </div>
      <p className="muted slip-foot">Printed from record {s.number}. The record in ColdStore is the official copy.</p>
    </section>
  )
}
