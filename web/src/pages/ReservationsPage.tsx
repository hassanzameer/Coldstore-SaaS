import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { api } from '../api/client'
import type { Customer, Lot, Paged, Reservation } from '../api/types'
import { CustomerPicker } from '../components/CustomerPicker'
import { bags, when } from '../lib/format'
import { EmptyRow, PageTitle } from '../components/Picture'
import { useT } from '../i18n/useT'

export function ReservationsPage() {
  const { t } = useT()
  const qc = useQueryClient()
  const list = useQuery({ queryKey: ['reservations', 'active'], queryFn: () => api<Paged<Reservation>>('/api/reservations?pageSize=200') })
  const release = useMutation({
    mutationFn: (id: string) => api<Reservation>(`/api/reservations/${id}/release`, { method: 'POST' }),
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['reservations'] }); qc.invalidateQueries({ queryKey: ['lots'] }) },
  })

  return (
    <section>
      <header className="page-header">
        <PageTitle picture="sack">
          <h1>{t('Reservations')}</h1>
          <p className="muted">{t('Hold bags for a planned pickup. Held bags can only leave on a pass that names the reservation.')}</p>
        </PageTitle>
      </header>
      <NewReservation />
      <div className="card table-card">
        <table>
          <thead>
            <tr><th>{t('Lot')}</th><th>{t('Customer')}</th><th>{t('Chamber')}</th><th className="num">{t('Bags')}</th><th>{t('Held for')}</th><th>{t('Expires')}</th><th /></tr>
          </thead>
          <tbody>
            {list.data?.items.map((r) => (
              <tr key={r.id}>
                <td>{r.lotNumber}</td>
                <td>{r.customerName}</td>
                <td>{r.chamberCode}</td>
                <td className="num">{bags(r.bags)}</td>
                <td>{r.heldFor ?? '—'}{r.note ? <span className="muted"> · {r.note}</span> : null}</td>
                <td>{r.expiresAt ? when(r.expiresAt) : 'No expiry'}</td>
                <td><button className="link" disabled={release.isPending} onClick={() => release.mutate(r.id)}>{t('Release')}</button></td>
              </tr>
            ))}
            {list.data?.items.length === 0 && <EmptyRow colSpan={7} picture="sack">{t('No active reservations.')}</EmptyRow>}
          </tbody>
        </table>
      </div>
    </section>
  )
}

function NewReservation() {
  const { t } = useT()
  const qc = useQueryClient()
  const [customer, setCustomer] = useState<Customer | null>(null)
  const [target, setTarget] = useState('')
  const [count, setCount] = useState('')
  const [heldFor, setHeldFor] = useState('')
  const [expires, setExpires] = useState('')
  const lots = useQuery({
    queryKey: ['lots', 'customer', customer?.id, 'all'],
    queryFn: () => api<Paged<Lot>>(`/api/lots?pageSize=200&customerId=${customer!.id}`),
    enabled: !!customer,
  })
  const options = (lots.data?.items ?? []).flatMap((l) =>
    l.chambers.map((c) => ({ value: `${l.id}:${c.chamberId}`, label: `${l.number} · ${c.chamberCode} · ${bags(c.bags - c.reserved)} free`, free: c.bags - c.reserved })),
  )
  const chosen = options.find((o) => o.value === target)

  const create = useMutation({
    mutationFn: () => {
      const [lotId, chamberId] = target.split(':')
      return api<Reservation>('/api/reservations', {
        method: 'POST',
        body: JSON.stringify({
          lotId, chamberId, bags: Number(count), heldFor: heldFor || null,
          // End of the chosen day in Pakistan time.
          expiresAt: expires ? `${expires}T23:59:59+05:00` : null,
        }),
      })
    },
    onSuccess: () => {
      setTarget(''); setCount(''); setHeldFor(''); setExpires('')
      qc.invalidateQueries({ queryKey: ['reservations'] })
      qc.invalidateQueries({ queryKey: ['lots'] })
    },
  })

  function submit(e: FormEvent) {
    e.preventDefault()
    create.mutate()
  }

  return (
    <form className="card form-grid" onSubmit={submit} aria-label="New reservation">
      <CustomerPicker value={customer} onChange={(c) => { setCustomer(c); setTarget('') }} />
      {customer && (
        <>
          <label>
            {t('Lot and chamber')}
            <select value={target} onChange={(e) => setTarget(e.target.value)}>
              <option value="">{t('Choose…')}</option>
              {options.map((o) => <option key={o.value} value={o.value} disabled={o.free <= 0}>{o.label}</option>)}
            </select>
          </label>
          <label>
            {t('Bags to hold')}
            <input type="number" min={1} max={chosen?.free} inputMode="numeric" value={count} onChange={(e) => setCount(e.target.value)} />
          </label>
          <label>{t('Held for')}<input value={heldFor} onChange={(e) => setHeldFor(e.target.value)} placeholder={t("Buyer's name")} /></label>
          <label>{t('Expires on (optional)')}<input type="date" value={expires} onChange={(e) => setExpires(e.target.value)} /></label>
          {create.isError && <p role="alert" className="error span-all">{create.error.message}</p>}
          <div className="actions span-all">
            <button type="submit" className="primary" disabled={!chosen || !(Number(count) > 0) || create.isPending}>Reserve {count ? bags(Number(count)) : ''} bags</button>
          </div>
        </>
      )}
    </form>
  )
}
