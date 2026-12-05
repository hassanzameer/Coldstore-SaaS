import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { api } from '../../api/client'
import type { Season } from '../../api/types'
import { useAuth } from '../../auth/useAuth'
import { date } from '../../lib/format'
import { useT } from '../../i18n/useT'

const blank = { name: '', startsOn: '', endsOn: '', isClosed: false }

export function SeasonsPage() {
  const { t } = useT()
  const { hasRole } = useAuth()
  const admin = hasRole('Owner', 'Admin')
  const qc = useQueryClient()
  const list = useQuery({ queryKey: ['seasons'], queryFn: () => api<Season[]>('/api/seasons') })
  const [form, setForm] = useState(blank)
  const [editing, setEditing] = useState<string | null>(null)
  const save = useMutation({
    mutationFn: () => api(editing ? `/api/seasons/${editing}` : '/api/seasons', { method: editing ? 'PUT' : 'POST', body: JSON.stringify(form) }),
    onSuccess: () => { setForm(blank); setEditing(null); qc.invalidateQueries({ queryKey: ['seasons'] }) },
  })

  function submit(e: FormEvent) {
    e.preventDefault()
    save.mutate()
  }

  return (
    <div className="stack">
      <p className="muted">{t('Every lot belongs to the season covering the day it arrived. Seasons cannot overlap. Season rent rates can be set per season under Rates.')}</p>
      {admin && (
        <form className="card form-grid" onSubmit={submit} aria-label={t('Season')}>
          <h2 className="span-all">{editing ? t('Edit season') : t('Add season')}</h2>
          <label>{t('Name')}<input required minLength={2} value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} placeholder={t('e.g. Potato 2027')} /></label>
          <label>{t('Starts on')}<input required type="date" value={form.startsOn} onChange={(e) => setForm({ ...form, startsOn: e.target.value })} /></label>
          <label>{t('Ends on')}<input required type="date" value={form.endsOn} min={form.startsOn || undefined} onChange={(e) => setForm({ ...form, endsOn: e.target.value })} /></label>
          {editing && (
            <label className="check"><input type="checkbox" checked={form.isClosed} onChange={(e) => setForm({ ...form, isClosed: e.target.checked })} />{t('Closed (no new lots)')}</label>
          )}
          <div className="actions span-all">
            <button type="submit" className="primary" disabled={save.isPending}>{t('Save')}</button>
            {editing && <button type="button" className="link" onClick={() => { setEditing(null); setForm(blank) }}>{t('Cancel')}</button>}
            {save.isError && <span role="alert" className="error">{save.error.message}</span>}
          </div>
        </form>
      )}
      <div className="card table-card">
        <table>
          <thead><tr><th>{t('Season')}</th><th>{t('Starts on')}</th><th>{t('Ends on')}</th><th>{t('Status')}</th><th /></tr></thead>
          <tbody>
            {list.data?.map((s) => (
              <tr key={s.id}>
                <td>{s.name}</td>
                <td>{date(s.startsOn)}</td>
                <td>{date(s.endsOn)}</td>
                <td>{s.isClosed ? t('Closed') : t('Open')}</td>
                <td>{admin && <button className="link" onClick={() => { setEditing(s.id); setForm({ name: s.name, startsOn: s.startsOn, endsOn: s.endsOn, isClosed: s.isClosed }) }}>{t('Edit')}</button>}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  )
}
