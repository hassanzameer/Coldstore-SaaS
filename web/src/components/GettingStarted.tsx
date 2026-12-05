import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import { api } from '../api/client'
import type { Commodity, Customer, Facility, InwardPass, Paged, StorageRate } from '../api/types'
import { useT } from '../i18n/useT'

interface Step { done: boolean; label: string; hint: string; to: string }

/**
 * The few things a new store sets up before its first inward pass, in order, each linking to its screen. Shown to an
 * owner or admin on the dashboard until every step is done, so a store can start without help from us.
 */
export function GettingStarted() {
  const { t } = useT()
  const opts = { staleTime: 30_000 }
  const facilities = useQuery({ queryKey: ['facilities'], queryFn: () => api<Facility[]>('/api/facilities'), ...opts })
  const commodities = useQuery({ queryKey: ['commodities'], queryFn: () => api<Commodity[]>('/api/commodities'), ...opts })
  const rates = useQuery({ queryKey: ['rates'], queryFn: () => api<StorageRate[]>('/api/rates'), ...opts })
  const customers = useQuery({ queryKey: ['customers', 'count'], queryFn: () => api<Paged<Customer>>('/api/customers?pageSize=1'), ...opts })
  const inward = useQuery({ queryKey: ['inward', 'count'], queryFn: () => api<Paged<InwardPass>>('/api/inward-passes?pageSize=1'), ...opts })
  const all = [facilities, commodities, rates, customers, inward]
  if (all.some((q) => q.isPending || q.isError)) return null

  const steps: Step[] = [
    { done: facilities.data!.some((f) => f.chamberCount > 0), label: t('Add your cold store and its chambers'), hint: t('With the number of bags each chamber holds.'), to: '/facilities' },
    { done: commodities.data!.length > 0, label: t('Add what you store'), hint: t('e.g. Potato, with varieties such as Cardinal or Seed.'), to: '/setup/commodities' },
    { done: rates.data!.length > 0, label: t('Set your rent rates'), hint: t('Rent per bag for the season or per month.'), to: '/rates' },
    { done: customers.data!.total > 0, label: t('Add your customers'), hint: t('Farmers and traders who store bags with you.'), to: '/customers' },
    { done: inward.data!.total > 0, label: t('Record your first inward pass'), hint: t('Print it or share it as a PDF on WhatsApp.'), to: '/inward/new' },
  ]
  if (steps.every((s) => s.done)) return null
  const next = steps.find((s) => !s.done)!
  return (
    <article className="card getting-started" aria-label={t('Getting started')}>
      <h2>{t('Getting started')}</h2>
      <p className="muted">{t('{done} of {n} done. Staff logins and season dates are under Setup.', { done: String(steps.filter((s) => s.done).length), n: String(steps.length) })}</p>
      <ol>
        {steps.map((s) => (
          <li key={s.to} className={s.done ? 'done' : undefined}>
            <span aria-hidden>{s.done ? '✓' : '○'}</span>{' '}
            {s.done ? s.label : <Link to={s.to}>{s.label}</Link>}
            {s === next && <span className="muted"> · {s.hint}</span>}
          </li>
        ))}
      </ol>
    </article>
  )
}
