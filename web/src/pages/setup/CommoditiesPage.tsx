import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { api } from '../../api/client'
import type { Commodity } from '../../api/types'
import { CommodityName, Picture } from '../../components/Picture'
import { useT } from '../../i18n/useT'

const blank = { name: '', nameUr: '', variety: '', defaultBagWeightKg: '' }

export function CommoditiesPage() {
  const { t } = useT()
  const qc = useQueryClient()
  const list = useQuery({ queryKey: ['commodities', 'all'], queryFn: () => api<Commodity[]>('/api/commodities?includeInactive=true') })
  const [form, setForm] = useState(blank)
  const [editing, setEditing] = useState<string | null>(null)
  const body = (f: typeof blank, isActive = true) => JSON.stringify({
    name: f.name, nameUr: f.nameUr || null, variety: f.variety || null, defaultBagWeightKg: Number(f.defaultBagWeightKg) || 0, isActive,
  })
  const save = useMutation({
    mutationFn: () => editing
      ? api(`/api/commodities/${editing}`, { method: 'PUT', body: body(form) })
      : api('/api/commodities', { method: 'POST', body: body(form) }),
    onSuccess: () => { setForm(blank); setEditing(null); qc.invalidateQueries({ queryKey: ['commodities'] }) },
  })
  const toggle = useMutation({
    mutationFn: (c: Commodity) => api(`/api/commodities/${c.id}`, {
      method: 'PUT',
      body: body({ name: c.name, nameUr: c.nameUr ?? '', variety: c.variety ?? '', defaultBagWeightKg: String(c.defaultBagWeightKg) }, !c.isActive),
    }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ['commodities'] }),
  })

  function submit(e: FormEvent) {
    e.preventDefault()
    save.mutate()
  }

  return (
    <div className="stack">
      <form className="card form-grid" onSubmit={submit} aria-label={t('Commodity')}>
        <h2 className="span-all">{editing ? t('Edit commodity') : t('Add commodity')}</h2>
        <label>{t('Name')}<input required minLength={2} value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} placeholder={t('e.g. Potato')} /></label>
        <label>{t('Name in Urdu')}<input dir="rtl" value={form.nameUr} onChange={(e) => setForm({ ...form, nameUr: e.target.value })} placeholder="آلو" /></label>
        <label>{t('Variety')}<input value={form.variety} onChange={(e) => setForm({ ...form, variety: e.target.value })} placeholder={t('e.g. Seed, Table, Lady Rosetta')} /></label>
        <label>{t('Typical bag weight (kg)')}<input type="number" min={0} step="0.1" value={form.defaultBagWeightKg} onChange={(e) => setForm({ ...form, defaultBagWeightKg: e.target.value })} />
          <span className="hint">{t('For reference only. Stock is counted in bags.')}</span>
        </label>
        <div className="actions span-all">
          <button type="submit" className="primary" disabled={save.isPending}>{t('Save')}</button>
          {editing && <button type="button" className="link" onClick={() => { setEditing(null); setForm(blank) }}>{t('Cancel')}</button>}
          {save.isError && <span role="alert" className="error">{save.error.message}</span>}
        </div>
      </form>
      <div className="card table-card">
        {list.data?.length === 0 && <p className="empty"><Picture name="sack" />{t('No commodities yet. Add one before the first inward pass.')}</p>}
        <table>
          <thead><tr><th>{t('Name')}</th><th>{t('Variety')}</th><th className="num">{t('Bag kg')}</th><th>{t('Status')}</th><th /></tr></thead>
          <tbody>
            {list.data?.map((c) => (
              <tr key={c.id} className={c.isActive ? undefined : 'cancelled'}>
                <td><CommodityName name={c.name} nameUr={c.nameUr}>{c.name}{c.nameUr && <span className="muted" dir="rtl"> · {c.nameUr}</span>}</CommodityName></td>
                <td>{c.variety ?? '—'}</td>
                <td className="num">{c.defaultBagWeightKg || '—'}</td>
                <td>{c.isActive ? t('Active') : t('Inactive')}</td>
                <td className="actions">
                  <button className="link" onClick={() => { setEditing(c.id); setForm({ name: c.name, nameUr: c.nameUr ?? '', variety: c.variety ?? '', defaultBagWeightKg: String(c.defaultBagWeightKg || '') }) }}>{t('Edit')}</button>
                  <button className="link" onClick={() => toggle.mutate(c)}>{c.isActive ? t('Deactivate') : t('Reactivate')}</button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  )
}
