import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Icon } from '../../components/Icon'
import { useState, type FormEvent } from 'react'
import { api } from '../../api/client'
import type { StaffUser, TenantRole } from '../../api/types'
import { useAuth } from '../../auth/useAuth'
import { when } from '../../lib/format'
import { useT } from '../../i18n/useT'

const roleHelp: Record<TenantRole, string> = {
  Owner: 'Everything, including other owners',
  Admin: 'Everything except changing owners',
  Manager: 'Gate, cancellations, payments and advances',
  Accountant: 'Rates, billing, payments, cheques and voids',
  Operator: 'Gate passes and stock only; no money figures',
}

export function StaffPage() {
  const { t } = useT()
  const { hasRole, user } = useAuth()
  const isOwner = hasRole('Owner')
  const roles: TenantRole[] = isOwner ? ['Owner', 'Admin', 'Manager', 'Accountant', 'Operator'] : ['Admin', 'Manager', 'Accountant', 'Operator']
  const qc = useQueryClient()
  const list = useQuery({ queryKey: ['users'], queryFn: () => api<StaffUser[]>('/api/users') })
  const refresh = () => { qc.invalidateQueries({ queryKey: ['users'] }); qc.invalidateQueries({ queryKey: ['subscription'] }) }

  const [form, setForm] = useState({ fullName: '', email: '', phone: '', password: '', role: 'Operator' as TenantRole })
  const add = useMutation({
    mutationFn: () => api<StaffUser>('/api/users', { method: 'POST', body: JSON.stringify({ ...form, phone: form.phone || null }) }),
    onSuccess: () => { setForm({ fullName: '', email: '', phone: '', password: '', role: 'Operator' }); refresh() },
  })

  function submit(e: FormEvent) {
    e.preventDefault()
    add.mutate()
  }

  return (
    <div className="stack">
      <form className="card form-grid" onSubmit={submit} aria-label={t('Add staff')}>
        <h2 className="span-all">{t('Add staff')}</h2>
        <label>{t('Full name')}<input required minLength={2} value={form.fullName} onChange={(e) => setForm({ ...form, fullName: e.target.value })} /></label>
        <label>{t('Email')}<input required type="email" value={form.email} onChange={(e) => setForm({ ...form, email: e.target.value })} /></label>
        <label>{t('Phone')}<input value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} placeholder="03xx-xxxxxxx" /></label>
        <label>{t('Starting password')}<input required minLength={8} type="text" autoComplete="off" value={form.password} onChange={(e) => setForm({ ...form, password: e.target.value })} /></label>
        <label>{t('Role')}
          <select value={form.role} onChange={(e) => setForm({ ...form, role: e.target.value as TenantRole })}>
            {roles.map((r) => <option key={r} value={r}>{t(r)}</option>)}
          </select>
          <span className="hint">{t(roleHelp[form.role])}</span>
        </label>
        <div className="actions span-all">
          <button type="submit" className="primary" disabled={add.isPending}><Icon name="plus" />{add.isPending ? t('Saving…') : t('Add staff')}</button>
          {add.isError && <span role="alert" className="error">{add.error.message}</span>}
          {add.isSuccess && <span className="success">{t('Added. Give them the email and starting password; they can change it under My password.')}</span>}
        </div>
      </form>

      <div className="card table-card">
        {list.isPending && <p className="muted">{t('Loading…')}</p>}
        {list.isError && <p role="alert" className="error">{list.error.message}</p>}
        <table>
          <thead><tr><th>{t('Name')}</th><th>{t('Email')}</th><th>{t('Role')}</th><th>{t('Last sign-in')}</th><th>{t('Status')}</th><th /></tr></thead>
          <tbody>
            {list.data?.map((u) => (
              <StaffRow key={u.id} user={u} roles={roles} self={u.id === user?.id} canTouch={isOwner || !u.roles.includes('Owner')} onChange={refresh} />
            ))}
          </tbody>
        </table>
      </div>
    </div>
  )
}

function StaffRow({ user: u, roles, self, canTouch, onChange }: { user: StaffUser; roles: TenantRole[]; self: boolean; canTouch: boolean; onChange: () => void }) {
  const { t } = useT()
  const role = u.roles[0] ?? 'Operator'
  const [mode, setMode] = useState<'none' | 'role' | 'password'>('none')
  const [newRole, setNewRole] = useState<TenantRole>(role)
  const [password, setPassword] = useState('')
  const act = useMutation({
    mutationFn: (op: 'role' | 'password' | 'deactivate' | 'reactivate') => {
      if (op === 'role') return api(`/api/users/${u.id}`, { method: 'PUT', body: JSON.stringify({ fullName: u.fullName, phone: u.phone, role: newRole }) })
      if (op === 'password') return api(`/api/users/${u.id}/reset-password`, { method: 'POST', body: JSON.stringify({ newPassword: password }) })
      return api(`/api/users/${u.id}/${op}`, { method: 'POST' })
    },
    onSuccess: () => { setMode('none'); setPassword(''); onChange() },
  })
  return (
    <tr className={u.isActive ? undefined : 'cancelled'}>
      <td>{u.fullName}{self && <span className="muted"> · {t('you')}</span>}</td>
      <td>{u.email}</td>
      <td>
        {mode === 'role' ? (
          <span className="inline-form">
            <select aria-label={t('New role')} value={newRole} onChange={(e) => setNewRole(e.target.value as TenantRole)}>
              {roles.map((r) => <option key={r} value={r}>{t(r)}</option>)}
            </select>
            <button className="secondary" disabled={newRole === role || act.isPending} onClick={() => act.mutate('role')}>{t('Save')}</button>
          </span>
        ) : t(role)}
      </td>
      <td>{u.lastLoginAt ? when(u.lastLoginAt) : '—'}</td>
      <td>{u.isActive ? t('Active') : t('Deactivated')}</td>
      <td>
        {canTouch && !self && mode === 'none' && (
          <span className="actions">
            <button className="link" onClick={() => setMode('role')}>{t('Change role')}</button>
            <button className="link" onClick={() => setMode('password')}>{t('Reset password')}</button>
            {u.isActive
              ? <button className="link danger" onClick={() => { if (window.confirm(t('Deactivate {name}? They are signed out at once.', { name: u.fullName }))) act.mutate('deactivate') }}>{t('Deactivate')}</button>
              : <button className="link" onClick={() => act.mutate('reactivate')}>{t('Reactivate')}</button>}
          </span>
        )}
        {mode === 'password' && (
          <span className="inline-form">
            <input aria-label={t('New password')} minLength={8} placeholder={t('New password (8+ characters)')} value={password} onChange={(e) => setPassword(e.target.value)} />
            <button className="secondary" disabled={password.length < 8 || act.isPending} onClick={() => act.mutate('password')}>{t('Set')}</button>
          </span>
        )}
        {mode !== 'none' && <button className="link" onClick={() => setMode('none')}>{t('Cancel')}</button>}
        {act.isError && <span role="alert" className="error">{act.error.message}</span>}
      </td>
    </tr>
  )
}
