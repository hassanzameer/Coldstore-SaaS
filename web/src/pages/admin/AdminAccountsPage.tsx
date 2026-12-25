import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { api } from '../../api/client'
import type { PlatformAdmin, PlatformAdminHistory, PlatformRight } from '../../api/types'
import { useAuth } from '../../auth/useAuth'
import { when } from '../../lib/format'

const rightLabels: { right: PlatformRight; label: string; help: string }[] = [
  { right: 'ManageSubscriptions', label: 'Subscriptions', help: "Change a cold store's plan and extend its trial" },
  { right: 'RecordPayments', label: 'Payments', help: 'Record subscription fees that cold stores paid' },
  { right: 'SuspendStores', label: 'Suspend stores', help: 'Suspend and reactivate cold stores' },
  { right: 'ManagePlans', label: 'Plans and prices', help: 'Create plans and change their prices and limits' },
]
const actionLabels: Record<string, string> = {
  'admin.created': 'Created',
  'admin.updated': 'Name or rights changed',
  'admin.deactivated': 'Deactivated',
  'admin.reactivated': 'Reactivated',
  'admin.password_reset': 'Password reset',
  'admin.deleted': 'Deleted',
}

interface Access { isMasterAdmin: boolean; rights: PlatformRight[] }

const summary = (a: Access) =>
  a.isMasterAdmin ? 'Everything, including admins' : rightLabels.filter((r) => a.rights.includes(r.right)).map((r) => r.label).join(', ') || 'View only'

export function AdminAccountsPage() {
  const { user } = useAuth()
  const qc = useQueryClient()
  const [editing, setEditing] = useState<PlatformAdmin | 'new' | null>(null)
  const admins = useQuery({ queryKey: ['platform-admins'], queryFn: () => api<PlatformAdmin[]>('/api/admin/admins') })
  const history = useQuery({ queryKey: ['platform-admins', 'history'], queryFn: () => api<PlatformAdminHistory[]>('/api/admin/admins/history') })
  const refresh = () => qc.invalidateQueries({ queryKey: ['platform-admins'] })

  return (
    <section>
      <header className="page-header row">
        <div>
          <h1>Admins</h1>
          <p className="muted">People who can sign in to this portal. Every admin can view cold stores and plans; you choose what each one may change.</p>
        </div>
        <button className="primary" onClick={() => setEditing('new')}>New admin</button>
      </header>
      {editing && (
        <AdminForm key={editing === 'new' ? 'new' : editing.id} admin={editing === 'new' ? null : editing} self={editing !== 'new' && editing.id === user?.id}
          onClose={() => setEditing(null)} onSaved={refresh} />
      )}
      {admins.isError && <p role="alert" className="error">{admins.error.message}</p>}
      <div className="card table-card">
        <table>
          <thead><tr><th>Name</th><th>Email</th><th>Type</th><th>Can change</th><th>Last sign-in</th><th>Status</th><th /></tr></thead>
          <tbody>
            {admins.isPending && <tr><td colSpan={7} className="muted">Loading…</td></tr>}
            {admins.data?.map((a) => (
              <AdminRow key={a.id} admin={a} self={a.id === user?.id} onEdit={() => setEditing(a)} onChange={refresh}
                onDeleted={() => { if (editing !== 'new' && editing?.id === a.id) setEditing(null); refresh() }} />
            ))}
          </tbody>
        </table>
      </div>
      <article className="card admin-history">
        <h2>History</h2>
        {history.data?.length === 0 && <p className="muted">No changes yet.</p>}
        {!!history.data?.length && (
          <table>
            <tbody>
              {history.data.map((h, i) => (
                <tr key={i}>
                  <td>{when(h.at)}</td>
                  <td>{actionLabels[h.action] ?? h.action}</td>
                  <td>{h.name} <span className="muted">{h.email}</span></td>
                  <td className="muted">{h.by ? `by ${h.by}` : ''}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </article>
    </section>
  )
}

function AdminForm({ admin, self, onClose, onSaved }: { admin: PlatformAdmin | null; self: boolean; onClose: () => void; onSaved: () => void }) {
  const [fullName, setFullName] = useState(admin?.fullName ?? '')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [isMasterAdmin, setMaster] = useState(admin?.isMasterAdmin ?? false)
  // A master admin has every right; if they are being limited, start from nothing rather than from everything.
  const [rights, setRights] = useState<PlatformRight[]>(admin && !admin.isMasterAdmin ? admin.rights : [])
  const save = useMutation({
    mutationFn: () => admin
      ? api(`/api/admin/admins/${admin.id}`, { method: 'PUT', body: JSON.stringify({ fullName, isMasterAdmin, rights }) })
      : api('/api/admin/admins', { method: 'POST', body: JSON.stringify({ fullName, email, password, isMasterAdmin, rights }) }),
    onSuccess: () => { onSaved(); onClose() },
  })
  const submit = (e: FormEvent) => { e.preventDefault(); save.mutate() }
  const toggle = (r: PlatformRight) => setRights(rights.includes(r) ? rights.filter((x) => x !== r) : [...rights, r])
  return (
    <form className="card form-grid" onSubmit={submit} aria-label={admin ? `Edit ${admin.fullName}` : 'New admin'}>
      <h2 className="span-all">{admin ? `Edit ${admin.fullName}` : 'New admin'}</h2>
      <label>Full name<input required minLength={2} maxLength={120} value={fullName} onChange={(e) => setFullName(e.target.value)} /></label>
      {!admin && <label>Email<input required type="email" autoComplete="off" value={email} onChange={(e) => setEmail(e.target.value)} /></label>}
      {!admin && <label>Starting password<input required minLength={8} autoComplete="off" value={password} onChange={(e) => setPassword(e.target.value)} /></label>}
      {!self && (
        <label>Type
          <select value={isMasterAdmin ? 'master' : 'admin'} onChange={(e) => setMaster(e.target.value === 'master')}>
            <option value="admin">Admin (limited rights)</option>
            <option value="master">Master admin</option>
          </select>
        </label>
      )}
      {self && <p className="muted span-all">You cannot change your own rights. Another master admin can.</p>}
      {!self && isMasterAdmin && <p className="muted span-all">A master admin can change everything, and can create, limit and delete other admins, including you.</p>}
      {!self && !isMasterAdmin && (
        <fieldset className="lines span-all">
          <legend>What this admin may change</legend>
          {rightLabels.map((r) => (
            <label key={r.right} className="check">
              <input type="checkbox" checked={rights.includes(r.right)} onChange={() => toggle(r.right)} />
              <span>{r.label} <span className="muted">· {r.help}</span></span>
            </label>
          ))}
        </fieldset>
      )}
      {save.isError && <p role="alert" className="error span-all">{save.error.message}</p>}
      <div className="actions span-all">
        <button type="button" className="link" onClick={onClose}>Cancel</button>
        <button type="submit" className="primary" disabled={save.isPending}>{admin ? 'Save changes' : 'Create admin'}</button>
      </div>
    </form>
  )
}

function AdminRow({ admin: a, self, onEdit, onChange, onDeleted }: { admin: PlatformAdmin; self: boolean; onEdit: () => void; onChange: () => void; onDeleted: () => void }) {
  const [mode, setMode] = useState<'none' | 'password' | 'delete'>('none')
  const [password, setPassword] = useState('')
  const url = `/api/admin/admins/${a.id}`
  const act = useMutation({
    mutationFn: (op: 'deactivate' | 'reactivate' | 'password' | 'delete') => {
      if (op === 'delete') return api(url, { method: 'DELETE' })
      if (op === 'password') return api(`${url}/reset-password`, { method: 'POST', body: JSON.stringify({ newPassword: password }) })
      return api(`${url}/${op}`, { method: 'POST' })
    },
    onSuccess: (_, op) => { setMode('none'); setPassword(''); if (op === 'delete') onDeleted(); else onChange() },
  })
  return (
    <tr className={a.isActive ? undefined : 'cancelled'}>
      <td>{a.fullName}{self && <span className="muted"> · you</span>}</td>
      <td>{a.email}</td>
      <td>{a.isMasterAdmin ? 'Master admin' : 'Admin'}</td>
      <td>{summary(a)}</td>
      <td>{a.lastLoginAt ? when(a.lastLoginAt) : 'Never'}</td>
      <td>{a.isActive ? 'Active' : 'Deactivated'}</td>
      <td>
        {mode === 'none' && (
          <span className="actions">
            <button className="link" onClick={onEdit}>Edit</button>
            {!self && <button className="link" onClick={() => setMode('password')}>Reset password</button>}
            {!self && <button className="link" disabled={act.isPending} onClick={() => act.mutate(a.isActive ? 'deactivate' : 'reactivate')}>{a.isActive ? 'Deactivate' : 'Reactivate'}</button>}
            {!self && <button className="link danger" onClick={() => setMode('delete')}>Delete</button>}
          </span>
        )}
        {mode === 'password' && (
          <form className="inline-form" onSubmit={(e) => { e.preventDefault(); act.mutate('password') }}>
            <input aria-label={`New password for ${a.fullName}`} placeholder="New password (8+ characters)" autoComplete="off" value={password} onChange={(e) => setPassword(e.target.value)} />
            <button type="submit" className="secondary" disabled={password.length < 8 || act.isPending}>Set</button>
            <button type="button" className="link" onClick={() => setMode('none')}>Cancel</button>
          </form>
        )}
        {mode === 'delete' && (
          <span className="inline-form">
            <span>Delete for good? They are signed out at once.</span>
            <button className="secondary danger" disabled={act.isPending} onClick={() => act.mutate('delete')}>Delete {a.fullName}</button>
            <button className="link" onClick={() => setMode('none')}>Keep</button>
          </span>
        )}
        {act.isError && <span role="alert" className="error">{act.error.message}</span>}
      </td>
    </tr>
  )
}
