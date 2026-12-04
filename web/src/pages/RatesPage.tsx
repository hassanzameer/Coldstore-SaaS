import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { api } from '../api/client'
import type { Commodity, Facility, RateBasis, SeasonalRentDue, StorageRate } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { date, rs } from '../lib/format'
import { useT } from '../i18n/useT'

const basisLabel: Record<RateBasis, string> = { PerSeason: 'per bag per season', PerMonth: 'per bag per 30 days', PerDay: 'per bag per day' }

export function RatesPage() {
  const { t } = useT()
  const { hasRole } = useAuth()
  const canEdit = hasRole('Owner', 'Admin', 'Accountant')
  const rates = useQuery({ queryKey: ['rates'], queryFn: () => api<StorageRate[]>('/api/rates') })
  const [editing, setEditing] = useState<StorageRate | 'new' | null>(null)

  return (
    <section>
      <header className="page-header row">
        <div>
          <h1>{t('Storage rates')}</h1>
          <p className="muted">{t("Rent per bag. The most specific active rate for a lot's facility, commodity and season is used.")}</p>
        </div>
        {canEdit && <button className="primary" onClick={() => setEditing('new')}>{t('Add rate')}</button>}
      </header>
      {canEdit && <SettingsCard />}
      {editing && <RateForm rate={editing === 'new' ? null : editing} onDone={() => setEditing(null)} />}
      <div className="card table-card">
        <table>
          <thead><tr><th>{t('Name')}</th><th>{t('Applies to')}</th><th className="num">{t('Rate')}</th><th>{t('From')}</th><th>{t('Status')}</th><th /></tr></thead>
          <tbody>
            {rates.data?.map((r) => (
              <tr key={r.id} className={r.isActive ? undefined : 'cancelled'}>
                <td>{r.name}</td>
                <td>{[r.commodityName ?? 'All commodities', r.facilityName ?? 'all facilities', r.seasonName ? `season ${r.seasonName}` : 'any season'].join(' · ')}</td>
                <td className="num">{rs(r.ratePerBag)} <span className="muted">{t(basisLabel[r.basis])}</span></td>
                <td>{date(r.effectiveFrom)}</td>
                <td>{t(r.isActive ? 'Active' : 'Inactive')}</td>
                <td>{canEdit && <button className="link" onClick={() => setEditing(r)}>{t('Edit')}</button>}</td>
              </tr>
            ))}
            {rates.data?.length === 0 && <tr><td colSpan={6} className="muted">{t('No rates yet. Add one so billing can charge rent.')}</td></tr>}
          </tbody>
        </table>
      </div>
    </section>
  )
}

function SettingsCard() {
  const { t } = useT()
  const qc = useQueryClient()
  const settings = useQuery({ queryKey: ['billing-settings'], queryFn: () => api<{ seasonalRentDue: SeasonalRentDue }>('/api/billing/settings') })
  const save = useMutation({
    mutationFn: (seasonalRentDue: SeasonalRentDue) => api('/api/billing/settings', { method: 'PUT', body: JSON.stringify({ seasonalRentDue }) }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ['billing-settings'] }),
  })
  if (!settings.data) return null
  return (
    <div className="card">
      <label className="inline">
        {t('Seasonal rent is billed')}
        <select value={settings.data.seasonalRentDue} onChange={(e) => save.mutate(e.target.value as SeasonalRentDue)} aria-label="Seasonal rent is billed">
          <option value="OnOutward">{t('when bags go out (full season per bag)')}</option>
          <option value="OnInward">{t('when bags come in (whole lot)')}</option>
        </select>
      </label>
    </div>
  )
}

function RateForm({ rate, onDone }: { rate: StorageRate | null; onDone: () => void }) {
  const { t } = useT()
  const qc = useQueryClient()
  const commodities = useQuery({ queryKey: ['commodities'], queryFn: () => api<Commodity[]>('/api/commodities') })
  const facilities = useQuery({ queryKey: ['facilities'], queryFn: () => api<Facility[]>('/api/facilities') })
  const [name, setName] = useState(rate?.name ?? '')
  const [basis, setBasis] = useState<RateBasis>(rate?.basis ?? 'PerSeason')
  const [amount, setAmount] = useState(rate ? String(rate.ratePerBag) : '')
  const [commodityId, setCommodityId] = useState(rate?.commodityId ?? '')
  const [facilityId, setFacilityId] = useState(rate?.facilityId ?? '')
  const [effectiveFrom, setEffectiveFrom] = useState(rate?.effectiveFrom ?? '')
  const [isActive, setActive] = useState(rate?.isActive ?? true)

  const save = useMutation({
    mutationFn: () =>
      api<StorageRate>(rate ? `/api/rates/${rate.id}` : '/api/rates', {
        method: rate ? 'PUT' : 'POST',
        body: JSON.stringify({
          name, basis, ratePerBag: Number(amount), commodityId: commodityId || null, facilityId: facilityId || null,
          seasonId: rate?.seasonId ?? null, effectiveFrom: effectiveFrom || null, isActive,
        }),
      }),
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['rates'] }); onDone() },
  })

  function submit(e: FormEvent) {
    e.preventDefault()
    save.mutate()
  }

  return (
    <form className="card form-grid" onSubmit={submit} aria-label="Storage rate">
      <label>{t('Name')}<input value={name} onChange={(e) => setName(e.target.value)} placeholder={t('Potato, per season')} /></label>
      <label>
        {t('Rate (Rs per bag)')}
        <input type="number" min={0} step="0.01" inputMode="decimal" value={amount} onChange={(e) => setAmount(e.target.value)} />
      </label>
      <label>
        {t('Charged')}
        <select value={basis} onChange={(e) => setBasis(e.target.value as RateBasis)}>
          <option value="PerSeason">{t('Per season')}</option>
          <option value="PerMonth">{t('Per 30 days')}</option>
          <option value="PerDay">{t('Per day')}</option>
        </select>
      </label>
      <label>
        {t('Commodity')}
        <select value={commodityId} onChange={(e) => setCommodityId(e.target.value)}>
          <option value="">{t('All commodities')}</option>
          {commodities.data?.map((c) => <option key={c.id} value={c.id}>{c.name}{c.variety ? ` (${c.variety})` : ''}</option>)}
        </select>
      </label>
      <label>
        {t('Facility')}
        <select value={facilityId} onChange={(e) => setFacilityId(e.target.value)}>
          <option value="">{t('All facilities')}</option>
          {facilities.data?.map((f) => <option key={f.id} value={f.id}>{f.name}</option>)}
        </select>
      </label>
      <label>{t('Effective from')}<input type="date" value={effectiveFrom} onChange={(e) => setEffectiveFrom(e.target.value)} /></label>
      <label className="check"><input type="checkbox" checked={isActive} onChange={(e) => setActive(e.target.checked)} /> {t('Active')}</label>
      {save.isError && <p role="alert" className="error span-all">{save.error.message}</p>}
      <div className="actions span-all">
        <button type="button" className="secondary" onClick={onDone}>{t('Cancel')}</button>
        <button type="submit" className="primary" disabled={name.trim().length < 2 || amount === '' || save.isPending}>{t(rate ? 'Save rate' : 'Add rate')}</button>
      </div>
    </form>
  )
}
