import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { api } from '../../api/client'
import type { AdminPlan } from '../../api/types'
import { useAuth } from '../../auth/useAuth'
import { rupees } from '../../lib/format'

type Draft = Omit<AdminPlan, 'id' | 'tenants'>
const blank: Draft = { code: '', name: '', maxFacilities: 1, maxChambers: 6, maxUsers: 5, monthlyPricePkr: 0, isActive: true }
const limit = (n: number) => (n > 0 ? n : 'Unlimited')

export function AdminPlansPage() {
  const canEdit = useAuth().can('ManagePlans')
  const plans = useQuery({ queryKey: ['admin-plans'], queryFn: () => api<AdminPlan[]>('/api/admin/plans') })
  const [editing, setEditing] = useState<AdminPlan | 'new' | null>(null)
  return (
    <section>
      <header className="page-header row">
        <div>
          <h1>Plans</h1>
          <p className="muted">Prices and limits. Limits of 0 mean unlimited. Retired plans stay on existing accounts but are not offered at sign-up.</p>
        </div>
        {canEdit && <button className="primary" onClick={() => setEditing('new')}>New plan</button>}
      </header>
      {editing && <PlanForm plan={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
      <div className="card table-card">
        <table>
          <thead><tr><th>Plan</th><th className="num">Price / month</th><th className="num">Facilities</th><th className="num">Chambers</th>
            <th className="num">Users</th><th className="num">Accounts</th><th /></tr></thead>
          <tbody>
            {plans.data?.map((p) => (
              <tr key={p.id} className={p.isActive ? undefined : 'cancelled'}>
                <td>{p.name} <span className="muted">{p.code}</span>{!p.isActive && <span className="badge">Retired</span>}</td>
                <td className="num">{rupees(p.monthlyPricePkr)}</td>
                <td className="num">{limit(p.maxFacilities)}</td>
                <td className="num">{limit(p.maxChambers)}</td>
                <td className="num">{limit(p.maxUsers)}</td>
                <td className="num">{p.tenants}</td>
                <td>{canEdit && <button className="link" onClick={() => setEditing(p)}>Edit</button>}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </section>
  )
}

function PlanForm({ plan, onClose }: { plan: AdminPlan | null; onClose: () => void }) {
  const qc = useQueryClient()
  const [d, setD] = useState<Draft>(plan ?? blank)
  const num = (k: keyof Draft) => (e: React.ChangeEvent<HTMLInputElement>) => setD({ ...d, [k]: Number(e.target.value) })
  const save = useMutation({
    mutationFn: () => api<AdminPlan>(plan ? `/api/admin/plans/${plan.id}` : '/api/admin/plans', { method: plan ? 'PUT' : 'POST', body: JSON.stringify(d) }),
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['admin-plans'] }); onClose() },
  })
  const submit = (e: FormEvent) => { e.preventDefault(); save.mutate() }
  return (
    <form className="card form-grid" onSubmit={submit} aria-label={plan ? `Edit ${plan.name}` : 'New plan'}>
      <label>Code<input required pattern="[a-z0-9-]{2,32}" disabled={!!plan} value={d.code} onChange={(e) => setD({ ...d, code: e.target.value })} placeholder="e.g. enterprise" /></label>
      <label>Name<input required minLength={2} value={d.name} onChange={(e) => setD({ ...d, name: e.target.value })} /></label>
      <label>Price per month (Rs)<input type="number" min={0} required value={d.monthlyPricePkr} onChange={num('monthlyPricePkr')} /></label>
      <label>Facilities<input type="number" min={0} value={d.maxFacilities} onChange={num('maxFacilities')} /></label>
      <label>Chambers<input type="number" min={0} value={d.maxChambers} onChange={num('maxChambers')} /></label>
      <label>Users<input type="number" min={0} value={d.maxUsers} onChange={num('maxUsers')} /></label>
      <label className="check"><input type="checkbox" checked={d.isActive} onChange={(e) => setD({ ...d, isActive: e.target.checked })} /> Offered at sign-up</label>
      {save.isError && <p role="alert" className="error span-all">{save.error.message}</p>}
      <div className="actions span-all">
        <button type="button" className="link" onClick={onClose}>Cancel</button>
        <button type="submit" className="primary" disabled={save.isPending}>{plan ? 'Save plan' : 'Create plan'}</button>
      </div>
    </form>
  )
}
