import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api/client'
import type { Customer, Paged } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { useDebounced } from '../lib/useDebounced'

export function CustomersPage() {
  const { hasRole } = useAuth()
  const money = hasRole('Owner', 'Admin', 'Manager', 'Accountant')
  const [search, setSearch] = useState('')
  const [adding, setAdding] = useState(false)
  const term = useDebounced(search.trim(), 250)
  const customers = useQuery({
    queryKey: ['customers', term],
    queryFn: () => api<Paged<Customer>>(`/api/customers?pageSize=100&search=${encodeURIComponent(term)}`),
  })

  return (
    <section>
      <header className="page-header row">
        <div>
          <h1>Customers</h1>
          <p className="muted">{customers.data ? `${customers.data.total} stock owners` : 'Farmers, traders and companies storing with you.'}</p>
        </div>
        {hasRole('Owner', 'Admin', 'Manager', 'Operator') && !adding && (
          <button className="primary" onClick={() => setAdding(true)}>Add customer</button>
        )}
      </header>
      {adding && <CustomerForm onDone={() => setAdding(false)} />}
      <input type="search" placeholder="Search name, code, phone, CNIC or village" value={search}
        onChange={(e) => setSearch(e.target.value)} aria-label="Search customers" className="search" />
      {customers.isError && <p role="alert" className="error">{customers.error.message}</p>}
      <div className="card table-card">
        <table>
          <thead>
            <tr><th>Code</th><th>Name</th><th>Father's name</th><th>Village / city</th><th>Phone</th></tr>
          </thead>
          <tbody>
            {customers.data?.items.map((c) => (
              <tr key={c.id}>
                <td>{c.code}</td>
                <td>{money ? <Link to={`/customers/${c.id}/account`}>{c.name}</Link> : c.name}{c.nameUr && <span className="muted" lang="ur"> · {c.nameUr}</span>}</td>
                <td>{c.fatherName ?? '—'}</td>
                <td>{[c.village, c.city].filter(Boolean).join(', ') || '—'}</td>
                <td>{c.phone ?? '—'}</td>
              </tr>
            ))}
            {customers.data?.items.length === 0 && (
              <tr><td colSpan={5} className="muted">No customers found.</td></tr>
            )}
          </tbody>
        </table>
      </div>
    </section>
  )
}

function CustomerForm({ onDone }: { onDone: () => void }) {
  const qc = useQueryClient()
  const [form, setForm] = useState({ name: '', fatherName: '', village: '', city: '', phone: '', cnic: '' })
  const set = (k: keyof typeof form) => (e: React.ChangeEvent<HTMLInputElement>) => setForm({ ...form, [k]: e.target.value })
  const save = useMutation({
    mutationFn: () =>
      api<Customer>('/api/customers', {
        method: 'POST',
        body: JSON.stringify(Object.fromEntries(Object.entries(form).map(([k, v]) => [k, v.trim() || null]))),
      }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['customers'] })
      onDone()
    },
  })

  function submit(e: FormEvent) {
    e.preventDefault()
    save.mutate()
  }

  return (
    <form className="card form-grid" onSubmit={submit} aria-label="New customer">
      <label>Name<input required minLength={2} value={form.name} onChange={set('name')} /></label>
      <label>Father's name<input value={form.fatherName} onChange={set('fatherName')} /></label>
      <label>Village<input value={form.village} onChange={set('village')} /></label>
      <label>City<input value={form.city} onChange={set('city')} /></label>
      <label>Phone<input type="tel" value={form.phone} onChange={set('phone')} /></label>
      <label>CNIC<input inputMode="numeric" placeholder="35202-1234567-1" value={form.cnic} onChange={set('cnic')} /></label>
      {save.isError && <p role="alert" className="error span-all">{save.error.message}</p>}
      <div className="actions span-all">
        <button type="button" className="secondary" onClick={onDone}>Cancel</button>
        <button type="submit" className="primary" disabled={save.isPending}>{save.isPending ? 'Saving…' : 'Save customer'}</button>
      </div>
    </form>
  )
}
