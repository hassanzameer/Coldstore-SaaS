import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Icon } from '../components/Icon'
import { useState, type FormEvent } from 'react'
import { api } from '../api/client'
import type { Chamber, Facility, FacilityType, PlanUsage } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { PageTitle, Picture } from '../components/Picture'
import { useT } from '../i18n/useT'

const typeLabel: Record<Facility['type'], string> = {
  ColdStorage: 'Cold storage',
  DryWarehouse: 'Dry warehouse',
  Mixed: 'Mixed',
}

const fmt = new Intl.NumberFormat('en-PK')
const blankFacility = { name: '', code: '', type: 'ColdStorage' as FacilityType, city: '', address: '', phone: '' }

export function FacilitiesPage() {
  const { t } = useT()
  const { hasRole } = useAuth()
  const admin = hasRole('Owner', 'Admin')
  const qc = useQueryClient()
  const facilities = useQuery({ queryKey: ['facilities', 'all'], queryFn: () => api<Facility[]>('/api/facilities?includeInactive=true') })
  const usage = useQuery({ queryKey: ['subscription'], queryFn: () => api<PlanUsage>('/api/subscription') })
  const [adding, setAdding] = useState(false)
  const [form, setForm] = useState(blankFacility)
  const add = useMutation({
    mutationFn: () => api<Facility>('/api/facilities', {
      method: 'POST',
      body: JSON.stringify({ ...form, code: form.code.toUpperCase(), city: form.city || null, address: form.address || null, phone: form.phone || null }),
    }),
    onSuccess: () => {
      setForm(blankFacility); setAdding(false)
      for (const k of ['facilities', 'occupancy', 'subscription']) qc.invalidateQueries({ queryKey: [k] })
    },
  })

  function submit(e: FormEvent) {
    e.preventDefault()
    add.mutate()
  }

  return (
    <section>
      <header className="page-header row">
        <PageTitle picture="cold-store">
          <h1>{t('Facilities')}</h1>
          {usage.data && (
            <p className="muted">
              {usage.data.plan.name} plan · {usage.data.facilities}/{usage.data.plan.maxFacilities} facilities ·{' '}
              {usage.data.chambers}/{usage.data.plan.maxChambers} chambers · {usage.data.users}/{usage.data.plan.maxUsers} users
            </p>
          )}
        </PageTitle>
        {admin && !adding && <button className="primary" onClick={() => setAdding(true)}><Icon name="plus" />{t('Add facility')}</button>}
      </header>

      {adding && (
        <form className="card form-grid" onSubmit={submit} aria-label={t('Add facility')}>
          <label>{t('Name')}<input required minLength={2} value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} placeholder={t('e.g. Okara Cold Store')} /></label>
          <label>{t('Short code')}<input required maxLength={16} pattern="[A-Za-z0-9-]+" value={form.code} onChange={(e) => setForm({ ...form, code: e.target.value })} placeholder="OKR1" />
            <span className="hint">{t('Printed on every gate pass number, e.g. OKR1-IN-000001. Letters, digits and dashes.')}</span>
          </label>
          <label>{t('Type')}
            <select value={form.type} onChange={(e) => setForm({ ...form, type: e.target.value as FacilityType })}>
              {Object.entries(typeLabel).map(([k, v]) => <option key={k} value={k}>{t(v)}</option>)}
            </select>
          </label>
          <label>{t('City')}<input value={form.city} onChange={(e) => setForm({ ...form, city: e.target.value })} /></label>
          <label>{t('Address')}<input value={form.address} onChange={(e) => setForm({ ...form, address: e.target.value })} /></label>
          <label>{t('Phone')}<input value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} /></label>
          <div className="actions span-all">
            <button type="submit" className="primary" disabled={add.isPending}>{t('Save')}</button>
            <button type="button" className="link" onClick={() => setAdding(false)}>{t('Cancel')}</button>
            {add.isError && <span role="alert" className="error">{add.error.message}</span>}
          </div>
        </form>
      )}

      {facilities.isPending && <p className="muted">{t('Loading…')}</p>}
      {facilities.isError && <p role="alert" className="error">{facilities.error.message}</p>}
      {facilities.data?.length === 0 && <p className="empty"><Picture name="cold-store" />{t('No facilities yet. An owner or admin can add one.')}</p>}

      <div className="grid">
        {facilities.data?.map((f) => <FacilityCard key={f.id} facility={f} admin={admin} />)}
      </div>
    </section>
  )
}

const blankChamber = { name: '', code: '', capacityBags: '', targetTempMinC: '', targetTempMaxC: '' }

function FacilityCard({ facility: f, admin }: { facility: Facility; admin: boolean }) {
  const { t } = useT()
  const qc = useQueryClient()
  const [open, setOpen] = useState(f.chamberCount === 0 && admin)
  const [form, setForm] = useState(blankChamber)
  const [editing, setEditing] = useState<Chamber | null>(null)
  const chambers = useQuery({
    queryKey: ['chambers', f.id],
    queryFn: () => api<Chamber[]>(`/api/facilities/${f.id}/chambers`),
    enabled: open,
  })
  const refresh = () => { for (const k of ['chambers', 'facilities', 'occupancy', 'subscription']) qc.invalidateQueries({ queryKey: [k] }) }
  const payload = (c: typeof blankChamber, isActive = true) => JSON.stringify({
    name: c.name, code: c.code.toUpperCase(), capacityBags: Number(c.capacityBags) || 0,
    targetTempMinC: c.targetTempMinC === '' ? null : Number(c.targetTempMinC), targetTempMaxC: c.targetTempMaxC === '' ? null : Number(c.targetTempMaxC), isActive,
  })
  const save = useMutation({
    mutationFn: () => editing
      ? api(`/api/facilities/${f.id}/chambers/${editing.id}`, { method: 'PUT', body: payload(form, editing.isActive) })
      : api(`/api/facilities/${f.id}/chambers`, { method: 'POST', body: payload(form) }),
    onSuccess: () => { setForm(blankChamber); setEditing(null); refresh() },
  })
  const toggle = useMutation({
    mutationFn: (c: Chamber) => api(`/api/facilities/${f.id}/chambers/${c.id}`, {
      method: 'PUT',
      body: payload({ name: c.name, code: c.code, capacityBags: String(c.capacityBags), targetTempMinC: c.targetTempMinC?.toString() ?? '', targetTempMaxC: c.targetTempMaxC?.toString() ?? '' }, !c.isActive),
    }),
    onSuccess: refresh,
  })
  const toggleFacility = useMutation({
    mutationFn: () => api(`/api/facilities/${f.id}`, {
      method: 'PUT',
      body: JSON.stringify({ name: f.name, code: f.code, type: f.type, city: f.city, address: f.address, phone: f.phone, isActive: !f.isActive }),
    }),
    onSuccess: refresh,
  })

  function submit(e: FormEvent) {
    e.preventDefault()
    save.mutate()
  }

  return (
    <article className="card">
      <div className="card-head">
        <div>
          <h2>{f.name}</h2>
          <p className="muted">
            {f.code} · {t(typeLabel[f.type])}
            {f.city ? ` · ${f.city}` : ''}
          </p>
        </div>
        {!f.isActive && <span className="badge">{t('Inactive')}</span>}
      </div>
      <dl className="stats">
        <div>
          <dt>{t('Chambers')}</dt>
          <dd>{f.chamberCount}</dd>
        </div>
        <div>
          <dt>{t('Capacity (bags)')}</dt>
          <dd>{fmt.format(f.capacityBags)}</dd>
        </div>
      </dl>
      <div className="actions">
        <button className="link" onClick={() => setOpen((o) => !o)} aria-expanded={open}>
          {t(open ? 'Hide chambers' : 'Show chambers')}
        </button>
        {admin && <button className="link" onClick={() => toggleFacility.mutate()}>{f.isActive ? t('Deactivate') : t('Reactivate')}</button>}
      </div>
      {toggleFacility.isError && <p role="alert" className="error">{toggleFacility.error.message}</p>}
      {open && (
        <>
          <table>
            <thead>
              <tr>
                <th>{t('Code')}</th>
                <th>{t('Name')}</th>
                <th className="num">{t('Capacity')}</th>
                <th className="num">Temp °C</th>
                {admin && <th />}
              </tr>
            </thead>
            <tbody>
              {chambers.data?.map((c) => (
                <tr key={c.id} className={c.isActive ? undefined : 'cancelled'}>
                  <td>{c.code}</td>
                  <td>{c.name}</td>
                  <td className="num">{c.capacityBags ? fmt.format(c.capacityBags) : t('No limit')}</td>
                  <td className="num">
                    {c.targetTempMinC ?? '–'} to {c.targetTempMaxC ?? '–'}
                  </td>
                  {admin && (
                    <td className="actions">
                      <button className="link" onClick={() => { setEditing(c); setForm({ name: c.name, code: c.code, capacityBags: String(c.capacityBags), targetTempMinC: c.targetTempMinC?.toString() ?? '', targetTempMaxC: c.targetTempMaxC?.toString() ?? '' }) }}>{t('Edit')}</button>
                      <button className="link" onClick={() => toggle.mutate(c)}>{c.isActive ? t('Deactivate') : t('Reactivate')}</button>
                    </td>
                  )}
                </tr>
              ))}
              {chambers.data?.length === 0 && <tr><td colSpan={5} className="muted">{t('No chambers yet.')}</td></tr>}
            </tbody>
          </table>
          {toggle.isError && <p role="alert" className="error">{toggle.error.message}</p>}
          {admin && (
            <form className="form-grid" onSubmit={submit} aria-label={t('Chamber')}>
              <h3 className="span-all">{editing ? t('Edit chamber {code}', { code: editing.code }) : t('Add chamber')}</h3>
              <label>{t('Name')}<input required value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} placeholder={t('e.g. Chamber 1')} /></label>
              <label>{t('Code')}<input required maxLength={16} pattern="[A-Za-z0-9-]+" value={form.code} onChange={(e) => setForm({ ...form, code: e.target.value })} placeholder="C1" /></label>
              <label>{t('Capacity (bags)')}<input type="number" min={0} value={form.capacityBags} onChange={(e) => setForm({ ...form, capacityBags: e.target.value })} />
                <span className="hint">{t('0 means no limit. Inward passes cannot overfill a chamber.')}</span>
              </label>
              <label>{t('Target temperature min °C')}<input type="number" step="0.5" value={form.targetTempMinC} onChange={(e) => setForm({ ...form, targetTempMinC: e.target.value })} /></label>
              <label>{t('Target temperature max °C')}<input type="number" step="0.5" value={form.targetTempMaxC} onChange={(e) => setForm({ ...form, targetTempMaxC: e.target.value })} />
                <span className="hint">{t('A target you set, not a sensor reading.')}</span>
              </label>
              <div className="actions span-all">
                <button type="submit" className="primary" disabled={save.isPending}>{t('Save chamber')}</button>
                {editing && <button type="button" className="link" onClick={() => { setEditing(null); setForm(blankChamber) }}>{t('Cancel')}</button>}
                {save.isError && <span role="alert" className="error">{save.error.message}</span>}
              </div>
            </form>
          )}
        </>
      )}
    </article>
  )
}
