import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { Link, NavLink, Navigate, Route, Routes } from 'react-router-dom'
import { api } from '../api/client'
import type { ChamberMove, Customer, FacilityOccupancy, GateRentQuote, Lot, OwnershipTransfer, Paged, StockCount, TransferRentPayer } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { CustomerPicker } from '../components/CustomerPicker'
import { bags, newRequestId, rupees, when } from '../lib/format'
import { EmptyRow, PageTitle } from '../components/Picture'
import { useT } from '../i18n/useT'

const invalidate = ['lots', 'occupancy', 'inventory', 'transfers', 'moves', 'counts', 'dashboard', 'movements']

/** Stock work that does not cross the gate: selling bags inside the store, moving chambers, and physical count corrections. */
export function StockToolsPage() {
  const { t } = useT()
  const { hasRole } = useAuth()
  const supervisor = hasRole('Owner', 'Admin', 'Manager')
  const admin = hasRole('Owner', 'Admin')
  return (
    <section>
      <header className="page-header">
        <PageTitle picture="sack">
          <h1>{t('Stock in store')}</h1>
          <p className="muted">{t('Changes to stock that stay inside the store. Every one is numbered, kept in the stock history and cannot be edited later.')}</p>
        </PageTitle>
      </header>
      <nav className="tabs" aria-label={t('Stock in store')}>
        <NavLink className="tab" to="/stock/sales">{t('Sold in store')}</NavLink>
        <NavLink className="tab" to="/stock/moves">{t('Chamber moves')}</NavLink>
        <NavLink className="tab" to="/stock/counts">{t('Stock counts')}</NavLink>
      </nav>
      <Routes>
        <Route index element={<Navigate to="sales" replace />} />
        <Route path="sales" element={<><SaleForm enabled={supervisor} /><SalesList /></>} />
        <Route path="moves" element={<><MoveForm /><MovesList /></>} />
        <Route path="counts" element={<><CountForm enabled={admin} /><CountsList /></>} />
        <Route path="*" element={<Navigate to="/stock" replace />} />
      </Routes>
    </section>
  )
}

function useFacility() {
  const occupancy = useQuery({ queryKey: ['occupancy'], queryFn: () => api<FacilityOccupancy[]>('/api/occupancy') })
  const [facilityId, setFacilityId] = useState('')
  const facility = occupancy.data?.find((f) => f.facilityId === (facilityId || occupancy.data?.[0]?.facilityId))
  const picker = occupancy.data && occupancy.data.length > 1 ? (
    <label>Facility
      <select value={facility?.facilityId ?? ''} onChange={(e) => setFacilityId(e.target.value)}>
        {occupancy.data.map((f) => <option key={f.facilityId} value={f.facilityId}>{f.name}</option>)}
      </select>
    </label>
  ) : null
  return { facility, picker }
}

function useCustomerLots(customer: Customer | null, facilityId?: string) {
  return useQuery({
    queryKey: ['lots', 'customer', customer?.id, facilityId],
    queryFn: () => api<Paged<Lot>>(`/api/lots?pageSize=200&customerId=${customer!.id}&facilityId=${facilityId}`),
    enabled: !!customer && !!facilityId,
  })
}

function SaleForm({ enabled }: { enabled: boolean }) {
  const { t } = useT()
  const qc = useQueryClient()
  const { hasRole } = useAuth()
  const mayOverride = hasRole('Owner', 'Admin')
  const { facility, picker } = useFacility()
  const [seller, setSeller] = useState<Customer | null>(null)
  const [buyer, setBuyer] = useState<Customer | null>(null)
  // The store itself buying the bags for cash (A47): the price clears the seller's dues first, the rest is paid in cash.
  const [storeBuys, setStoreBuys] = useState(false)
  const [qty, setQty] = useState<Record<string, string>>({})
  const [rentPaidBy, setRentPaidBy] = useState<TransferRentPayer>('Buyer')
  const [price, setPrice] = useState('')
  const [remarks, setRemarks] = useState('')
  const [overrideDues, setOverrideDues] = useState(false)
  const [overrideReason, setOverrideReason] = useState('')
  const [requestId, setRequestId] = useState(newRequestId)
  const [done, setDone] = useState<OwnershipTransfer | null>(null)
  const lots = useCustomerLots(seller, facility?.facilityId)

  const rows = (lots.data?.items ?? []).flatMap((lot) => lot.chambers.map((c) => ({ lot, chamber: c, available: c.bags - c.reserved })))
  const lines = rows.map((r) => ({ lotId: r.lot.id, chamberId: r.chamber.chamberId, bags: Number(qty[`${r.lot.id}:${r.chamber.chamberId}`]) || 0 }))
    .filter((l) => l.bags > 0)
  const total = lines.reduce((s, l) => s + l.bags, 0)
  const over = rows.some((r) => (Number(qty[`${r.lot.id}:${r.chamber.chamberId}`]) || 0) > r.available)
  // The seller's dues block the sale; when the seller pays the season rent, that rent is collected first too (D1).
  const sellerPays = storeBuys || rentPaidBy === 'Seller'
  const quote = useQuery({
    queryKey: ['dues', 'rent-quote', seller?.id, sellerPays ? lines : [], sellerPays],
    queryFn: () => api<GateRentQuote>('/api/outward-passes/rent-quote', {
      method: 'POST', body: JSON.stringify({ customerId: seller!.id, lines: sellerPays ? lines : [], sellerPaidSale: sellerPays }),
    }),
    enabled: !!seller && !over,
    placeholderData: keepPreviousData,
  })
  const toCollect = quote.data?.toCollect ?? 0
  const rentOnThese = quote.data?.seasonRentOnTheseBags ?? 0
  const blocked = !storeBuys && toCollect > 0 && !(overrideDues && overrideReason.trim().length >= 5)
  const priceValue = Number(price) || 0
  const cashToPay = Math.max(0, priceValue - toCollect)
  const ready = !!seller && total > 0 && !over && !blocked
    && (storeBuys ? priceValue > 0 && !quote.isFetching : !!buyer && seller.id !== buyer.id)

  const save = useMutation({
    mutationFn: () => api<OwnershipTransfer>('/api/ownership-transfers', {
      method: 'POST',
      headers: { 'Idempotency-Key': requestId },
      body: JSON.stringify({
        facilityId: facility!.facilityId, fromCustomerId: seller!.id, toCustomerId: storeBuys ? '00000000-0000-0000-0000-000000000000' : buyer!.id,
        lines, rentPaidBy: storeBuys ? 'Seller' : rentPaidBy, storeBuys,
        agreedPrice: price ? Number(price) : null, remarks: remarks || null,
        overrideDues: !storeBuys && overrideDues, overrideReason: !storeBuys && overrideDues ? overrideReason : null,
      }),
    }),
    onSuccess: (x) => {
      setDone(x); setQty({}); setPrice(''); setRemarks(''); setOverrideDues(false); setOverrideReason(''); setBuyer(null)
      setRequestId(newRequestId())
      for (const k of [...invalidate, 'statement', 'receivables', 'dues']) qc.invalidateQueries({ queryKey: [k] })
    },
  })

  if (!enabled) return <p className="muted">{t('Only an owner, admin or manager can record a sale inside the store.')}</p>

  function submit(e: FormEvent) {
    e.preventDefault()
    setDone(null)
    const question = storeBuys
      ? t('The store buys {bags} bags from {from} for {price}. Pay {cash} in cash?', { bags: bags(total), from: seller!.name, price: rupees(priceValue), cash: rupees(cashToPay) })
      : t('Transfer {bags} bags from {from} to {to}? This changes who owns the bags.', { bags: bags(total), from: seller!.name, to: buyer!.name })
    if (window.confirm(question)) save.mutate()
  }

  return (
    <form className="card form-grid" onSubmit={submit} aria-label={t('Sell bags inside the store')}>
      <h2 className="span-all">{t('Sell bags inside the store')}</h2>
      <p className="span-all muted">{t('The bags stay in their chamber; only the owner changes. The buyer gets a new lot number on the slip.')}</p>
      {picker}
      <div className="span-all"><strong>{t('Seller')}</strong><CustomerPicker value={seller} onChange={(c) => { setSeller(c); setQty({}) }} /></div>
      {seller && toCollect > 0 && !storeBuys && (
        <div className="span-all warning" role="status">
          {t('{name} owes {amount}. Stored bags are security for this, so the sale is blocked unless an owner or admin overrides.', { name: seller.name, amount: rupees(toCollect) })}
          {rentOnThese > 0 && <> {t('Includes season rent on the sold bags: {amount}.', { amount: rupees(rentOnThese) })}</>}
          {mayOverride && (
            <>
              <label className="check"><input type="checkbox" checked={overrideDues} onChange={(e) => setOverrideDues(e.target.checked)} />{t('Override and record the reason')}</label>
              {overrideDues && <input aria-label={t('Override reason')} placeholder={t('e.g. Buyer will pay the advance directly')} value={overrideReason} onChange={(e) => setOverrideReason(e.target.value)} />}
            </>
          )}
        </div>
      )}
      {seller && (
        <div className="span-all table-card">
          <table>
            <thead><tr><th>{t('Lot')}</th><th>{t('Chamber')}</th><th className="num">{t('Free bags')}</th><th className="num">{t('Bags to sell')}</th></tr></thead>
            <tbody>
              {rows.map((r) => {
                const k = `${r.lot.id}:${r.chamber.chamberId}`
                const v = Number(qty[k]) || 0
                return (
                  <tr key={k}>
                    <td>{r.lot.number} <span className="muted">{r.lot.commodityName}{r.lot.bagMark ? ` · ${r.lot.bagMark}` : ''}</span></td>
                    <td>{r.chamber.chamberCode}</td>
                    <td className="num">{bags(r.available)}{r.chamber.reserved > 0 && <span className="muted"> ({bags(r.chamber.reserved)} {t('reserved')})</span>}</td>
                    <td className="num"><input className="qty" type="number" min={0} max={r.available} aria-label={`Bags from ${r.lot.number} ${r.chamber.chamberCode}`} value={qty[k] ?? ''} onChange={(e) => setQty({ ...qty, [k]: e.target.value })} aria-invalid={v > r.available} /></td>
                  </tr>
                )
              })}
              {lots.data && rows.length === 0 && <EmptyRow colSpan={4} picture="sack">{t('This customer has no bags in this facility.')}</EmptyRow>}
            </tbody>
          </table>
        </div>
      )}
      <fieldset className="span-all">
        <legend>{t('Who is buying?')}</legend>
        <label className="check"><input type="radio" name="buyerKind" checked={!storeBuys} onChange={() => setStoreBuys(false)} />{t('Another customer')}</label>
        <label className="check"><input type="radio" name="buyerKind" checked={storeBuys} onChange={() => setStoreBuys(true)} />{t('The store buys for cash')}</label>
      </fieldset>
      {!storeBuys && (
        <>
          <div className="span-all"><strong>{t('Buyer')}</strong><CustomerPicker value={buyer} onChange={setBuyer} /></div>
          <fieldset className="span-all">
            <legend>{t('Who pays the season rent on these bags?')}</legend>
            <label className="check"><input type="radio" name="rent" checked={rentPaidBy === 'Buyer'} onChange={() => setRentPaidBy('Buyer')} />{t('Buyer, when the bags go out')}</label>
            <label className="check"><input type="radio" name="rent" checked={rentPaidBy === 'Seller'} onChange={() => setRentPaidBy('Seller')} />{t('Seller, billed this month for the sold bags')}</label>
          </fieldset>
        </>
      )}
      {storeBuys ? (
        <label>{t('Price the store pays (Rs)')}<input type="number" min={1} step="1" value={price} onChange={(e) => setPrice(e.target.value)} />
          <span className="hint">{t("Credited to the seller's account. It clears what they owe first; only the rest is paid in cash.")}</span>
        </label>
      ) : (
        <label>{t('Agreed price (for the record)')}<input type="number" min={0} step="1" value={price} onChange={(e) => setPrice(e.target.value)} />
          <span className="hint">{t('Not posted to any account. Use Cheques to record money that passes through the store.')}</span>
        </label>
      )}
      <label>{t('Remarks')}<input value={remarks} onChange={(e) => setRemarks(e.target.value)} /></label>
      {storeBuys && seller && priceValue > 0 && (
        <div className="span-all card settle" role="status" aria-label={t('Settlement')}>
          <div>{t('Price')}: <strong>{rupees(priceValue)}</strong></div>
          <div>{t('Clears what {name} owes', { name: seller.name })}: <strong>{rupees(Math.min(priceValue, toCollect))}</strong>
            {rentOnThese > 0 && <span className="muted"> ({t('includes season rent on these bags: {amount}', { amount: rupees(rentOnThese) })})</span>}</div>
          <div>{t('Pay in cash')}: <strong>{rupees(cashToPay)}</strong></div>
          {priceValue < toCollect && <div className="muted">{t('{amount} stays owed after this purchase.', { amount: rupees(toCollect - priceValue) })}</div>}
        </div>
      )}
      <div className="actions span-all">
        <button type="submit" className="primary" disabled={!ready || save.isPending}>{save.isPending ? t('Saving…') : storeBuys ? t('Store buys {bags} bags', { bags: bags(total) }) : t('Record sale of {bags} bags', { bags: bags(total) })}</button>
        {over && <span className="error">{t('More bags entered than are free.')}</span>}
        {save.isError && <span role="alert" className="error">{save.error.message}</span>}
        {done && <span className="success">{t('Recorded {number}.', { number: done.number })}
          {done.isStorePurchase && <> {t('Pay {amount} in cash.', { amount: rupees(done.cashPaidOut ?? 0) })}</>}{' '}
          <Link to={`/print/transfer/${done.id}`}>{t('Print slip')}</Link></span>}
      </div>
    </form>
  )
}

function SalesList() {
  const { t } = useT()
  const { hasRole } = useAuth()
  const supervisor = hasRole('Owner', 'Admin', 'Manager')
  const list = useQuery({ queryKey: ['transfers'], queryFn: () => api<Paged<OwnershipTransfer>>('/api/ownership-transfers?pageSize=50') })
  return (
    <div className="card table-card">
      <table>
        <thead><tr><th>{t('Number')}</th><th>{t('When')}</th><th>{t('Seller')}</th><th>{t('Buyer')}</th><th className="num">{t('Bags')}</th><th>{t('Rent paid by')}</th><th /></tr></thead>
        <tbody>
          {list.data?.items.map((x) => (
            <tr key={x.id} className={x.status === 'Cancelled' ? 'cancelled' : undefined}>
              <td>{x.number}{x.status === 'Cancelled' && <span className="muted"> · {t('Cancelled')}</span>}</td>
              <td>{when(x.transferredAt)}</td>
              <td><span className="name-code"><span>{x.fromCustomerName}</span><span className="code">{x.fromCustomerCode}</span></span></td>
              <td><span className="name-code"><span>{x.isStorePurchase ? <strong>{t('The store')}</strong> : x.toCustomerName}</span><span className="code">{x.toCustomerCode}</span></span></td>
              <td className="num">{bags(x.totalBags)}</td>
              <td>{t(x.rentPaidBy === 'Buyer' ? 'Buyer' : 'Seller')}</td>
              <td className="actions">
                <Link to={`/print/transfer/${x.id}`}>{t('Print')}</Link>
                {supervisor && x.status === 'Posted' && <CancelTransfer id={x.id} />}
              </td>
            </tr>
          ))}
          {list.data?.items.length === 0 && <EmptyRow colSpan={7} picture="sack">{t('No sales inside the store yet.')}</EmptyRow>}
        </tbody>
      </table>
    </div>
  )
}

function CancelTransfer({ id }: { id: string }) {
  const { t } = useT()
  const qc = useQueryClient()
  const [open, setOpen] = useState(false)
  const [reason, setReason] = useState('')
  const cancel = useMutation({
    mutationFn: () => api(`/api/ownership-transfers/${id}/cancel`, { method: 'POST', body: JSON.stringify({ reason }) }),
    onSuccess: () => { setOpen(false); for (const k of invalidate) qc.invalidateQueries({ queryKey: [k] }) },
  })
  if (!open) return <button className="link" onClick={() => setOpen(true)}>{t('Cancel')}</button>
  return (
    <span className="inline-form">
      <input aria-label={t('Reason')} placeholder={t('Reason')} value={reason} onChange={(e) => setReason(e.target.value)} />
      <button className="secondary" disabled={reason.trim().length < 5 || cancel.isPending} onClick={() => cancel.mutate()}>{t('Cancel sale')}</button>
      {cancel.isError && <span role="alert" className="error">{cancel.error.message}</span>}
    </span>
  )
}

function LotChamberPicker({ customer, facilityId, value, onChange }: {
  customer: Customer | null; facilityId?: string; value: string; onChange: (lotId: string, chamberId: string, onHand: number) => void
}) {
  const { t } = useT()
  const lots = useCustomerLots(customer, facilityId)
  const rows = (lots.data?.items ?? []).flatMap((lot) => lot.chambers.map((c) => ({ lot, c })))
  return (
    <label>{t('Lot and chamber')}
      <select required value={value} onChange={(e) => {
        const r = rows.find((x) => `${x.lot.id}:${x.c.chamberId}` === e.target.value)
        if (r) onChange(r.lot.id, r.c.chamberId, r.c.bags)
      }}>
        <option value="">{t('Choose…')}</option>
        {rows.map(({ lot, c }) => (
          <option key={`${lot.id}:${c.chamberId}`} value={`${lot.id}:${c.chamberId}`}>
            {lot.number} · {c.chamberCode} · {bags(c.bags)} {t('bags')}{c.reserved ? ` (${bags(c.reserved)} ${t('reserved')})` : ''}
          </option>
        ))}
      </select>
    </label>
  )
}

function MoveForm() {
  const { t } = useT()
  const qc = useQueryClient()
  const { facility, picker } = useFacility()
  const [customer, setCustomer] = useState<Customer | null>(null)
  const [sel, setSel] = useState({ key: '', lotId: '', from: '', onHand: 0 })
  const [to, setTo] = useState('')
  const [count, setCount] = useState('')
  const [remarks, setRemarks] = useState('')
  const [requestId, setRequestId] = useState(newRequestId)
  const move = useMutation({
    mutationFn: () => api<ChamberMove>('/api/stock/moves', {
      method: 'POST', headers: { 'Idempotency-Key': requestId },
      body: JSON.stringify({ lotId: sel.lotId, fromChamberId: sel.from, toChamberId: to, bags: Number(count), remarks: remarks || null }),
    }),
    onSuccess: () => { setSel({ key: '', lotId: '', from: '', onHand: 0 }); setTo(''); setCount(''); setRemarks(''); setRequestId(newRequestId()); for (const k of invalidate) qc.invalidateQueries({ queryKey: [k] }) },
  })
  const targets = facility?.chambers.filter((c) => c.chamberId !== sel.from) ?? []
  return (
    <form className="card form-grid" onSubmit={(e) => { e.preventDefault(); move.mutate() }} aria-label={t('Move bags to another chamber')}>
      <h2 className="span-all">{t('Move bags to another chamber')}</h2>
      {picker}
      <div className="span-all"><CustomerPicker value={customer} onChange={(c) => { setCustomer(c); setSel({ key: '', lotId: '', from: '', onHand: 0 }) }} /></div>
      <LotChamberPicker customer={customer} facilityId={facility?.facilityId} value={sel.key}
        onChange={(lotId, from, onHand) => setSel({ key: `${lotId}:${from}`, lotId, from, onHand })} />
      <label>{t('To chamber')}
        <select required value={to} onChange={(e) => setTo(e.target.value)}>
          <option value="">{t('Choose…')}</option>
          {targets.map((c) => <option key={c.chamberId} value={c.chamberId}>{c.code} · {c.capacityBags ? `${bags(c.freeBags)} ${t('free')}` : t('No limit')}</option>)}
        </select>
      </label>
      <label>{t('Bags')}<input required type="number" min={1} max={sel.onHand || undefined} value={count} onChange={(e) => setCount(e.target.value)} /></label>
      <label>{t('Remarks')}<input value={remarks} onChange={(e) => setRemarks(e.target.value)} /></label>
      <div className="actions span-all">
        <button type="submit" className="primary" disabled={!sel.lotId || !to || !(Number(count) > 0) || move.isPending}>{t('Move bags')}</button>
        {move.isError && <span role="alert" className="error">{move.error.message}</span>}
        {move.isSuccess && <span className="success">{t('Moved: {number}', { number: move.data.number })}</span>}
      </div>
    </form>
  )
}

function MovesList() {
  const { t } = useT()
  const list = useQuery({ queryKey: ['moves'], queryFn: () => api<Paged<ChamberMove>>('/api/stock/moves?pageSize=50') })
  return (
    <div className="card table-card">
      <table>
        <thead><tr><th>{t('Number')}</th><th>{t('When')}</th><th>{t('Customer')}</th><th>{t('Lot')}</th><th>{t('From')}</th><th>{t('To')}</th><th className="num">{t('Bags')}</th></tr></thead>
        <tbody>
          {list.data?.items.map((m) => (
            <tr key={m.id}><td>{m.number}</td><td>{when(m.movedAt)}</td><td>{m.customerName}</td><td>{m.lotNumber}</td><td>{m.fromChamberCode}</td><td>{m.toChamberCode}</td><td className="num">{bags(m.bags)}</td></tr>
          ))}
          {list.data?.items.length === 0 && <EmptyRow colSpan={7} picture="sack">{t('No chamber moves yet.')}</EmptyRow>}
        </tbody>
      </table>
    </div>
  )
}

function CountForm({ enabled }: { enabled: boolean }) {
  const { t } = useT()
  const qc = useQueryClient()
  const { facility, picker } = useFacility()
  const [customer, setCustomer] = useState<Customer | null>(null)
  const [sel, setSel] = useState({ key: '', lotId: '', chamberId: '', onHand: 0 })
  const [counted, setCounted] = useState('')
  const [reason, setReason] = useState('')
  const save = useMutation({
    mutationFn: () => api<StockCount>('/api/stock/counts', {
      method: 'POST', body: JSON.stringify({ lotId: sel.lotId, chamberId: sel.chamberId, countedBags: Number(counted), reason }),
    }),
    onSuccess: () => { setSel({ key: '', lotId: '', chamberId: '', onHand: 0 }); setCounted(''); setReason(''); for (const k of invalidate) qc.invalidateQueries({ queryKey: [k] }) },
  })
  if (!enabled) return <p className="muted">{t('Only an owner or admin can correct stock after a physical count.')}</p>
  const diff = counted === '' ? 0 : Number(counted) - sel.onHand
  return (
    <form className="card form-grid" onSubmit={(e) => { e.preventDefault(); if (window.confirm(t('Change the books by {diff} bags?', { diff: diff > 0 ? `+${diff}` : String(diff) }))) save.mutate() }} aria-label={t('Correct stock after a physical count')}>
      <h2 className="span-all">{t('Correct stock after a physical count')}</h2>
      <p className="span-all muted">{t('Use only when bags were counted and the number differs from the books, e.g. rotten bags thrown out. Gate passes stay the normal way to move stock.')}</p>
      {picker}
      <div className="span-all"><CustomerPicker value={customer} onChange={(c) => { setCustomer(c); setSel({ key: '', lotId: '', chamberId: '', onHand: 0 }) }} /></div>
      <LotChamberPicker customer={customer} facilityId={facility?.facilityId} value={sel.key}
        onChange={(lotId, chamberId, onHand) => setSel({ key: `${lotId}:${chamberId}`, lotId, chamberId, onHand })} />
      <label>{t('Bags counted')}<input required type="number" min={0} value={counted} onChange={(e) => setCounted(e.target.value)} />
        {sel.lotId && <span className="hint">{t('Books say {n}. Difference: {d}', { n: bags(sel.onHand), d: counted === '' ? '—' : (diff > 0 ? `+${diff}` : String(diff)) })}</span>}
      </label>
      <label className="span-all">{t('Reason')}<input required minLength={5} value={reason} onChange={(e) => setReason(e.target.value)} placeholder={t('e.g. 3 rotten bags removed with the farmer present')} /></label>
      <div className="actions span-all">
        <button type="submit" className="primary" disabled={!sel.lotId || counted === '' || diff === 0 || reason.trim().length < 5 || save.isPending}>{t('Post correction')}</button>
        {save.isError && <span role="alert" className="error">{save.error.message}</span>}
        {save.isSuccess && <span className="success">{t('Posted {number}.', { number: save.data.number })}</span>}
      </div>
    </form>
  )
}

function CountsList() {
  const { t } = useT()
  const list = useQuery({ queryKey: ['counts'], queryFn: () => api<Paged<StockCount>>('/api/stock/counts?pageSize=50') })
  return (
    <div className="card table-card">
      <table>
        <thead><tr><th>{t('Number')}</th><th>{t('When')}</th><th>{t('Customer')}</th><th>{t('Lot')}</th><th>{t('Chamber')}</th><th className="num">{t('Books')}</th><th className="num">{t('Counted')}</th><th className="num">{t('Difference')}</th><th>{t('Reason')}</th><th>{t('By')}</th></tr></thead>
        <tbody>
          {list.data?.items.map((c) => (
            <tr key={c.id}><td>{c.number}</td><td>{when(c.countedAt)}</td><td>{c.customerName}</td><td>{c.lotNumber}</td><td>{c.chamberCode}</td>
              <td className="num">{bags(c.bookBags)}</td><td className="num">{bags(c.countedBags)}</td><td className="num">{c.difference > 0 ? `+${c.difference}` : c.difference}</td><td>{c.reason}</td><td>{c.countedBy ?? '—'}</td></tr>
          ))}
          {list.data?.items.length === 0 && <EmptyRow colSpan={10} picture="sack">{t('No count corrections yet.')}</EmptyRow>}
        </tbody>
      </table>
    </div>
  )
}
