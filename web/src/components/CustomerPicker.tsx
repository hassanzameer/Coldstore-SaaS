import { useQuery } from '@tanstack/react-query'
import { useMemo, useState } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api/client'
import type { Customer, Paged } from '../api/types'
import { useDebounced } from '../lib/useDebounced'

/** Search-as-you-type customer chooser used on gate pass forms. */
export function CustomerPicker({ value, onChange }: { value: Customer | null; onChange: (c: Customer | null) => void }) {
  const [search, setSearch] = useState('')
  const term = useDebounced(search.trim(), 250)
  const results = useQuery({
    queryKey: ['customers', 'pick', term],
    queryFn: () => api<Paged<Customer>>(`/api/customers?pageSize=8&search=${encodeURIComponent(term)}`),
    enabled: !value && term.length >= 2,
  })
  const items = useMemo(() => results.data?.items ?? [], [results.data])

  if (value)
    return (
      <div className="span-all picked">
        <span className="label">Customer</span>
        <div>
          <strong>{value.name}</strong> <span className="muted">{value.code}{value.fatherName ? ` · s/o ${value.fatherName}` : ''}{value.village ? ` · ${value.village}` : ''}</span>{' '}
          <button type="button" className="link" onClick={() => onChange(null)}>Change</button>
        </div>
      </div>
    )

  return (
    <div className="span-all picker">
      <label>
        Customer
        <input type="search" value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Type name, code, phone or CNIC" />
      </label>
      {items.length > 0 && (
        <ul role="listbox" aria-label="Matching customers">
          {items.map((c) => (
            <li key={c.id}>
              <button type="button" role="option" aria-selected={false} onClick={() => onChange(c)}>
                <strong>{c.name}</strong> <span className="muted">{c.code}{c.fatherName ? ` · s/o ${c.fatherName}` : ''}{c.village ? ` · ${c.village}` : ''}</span>
              </button>
            </li>
          ))}
        </ul>
      )}
      {term.length >= 2 && results.data?.items.length === 0 && (
        <p className="muted">No match. <Link to="/customers">Add the customer</Link> first.</p>
      )}
    </div>
  )
}
