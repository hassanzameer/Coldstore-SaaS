import { useCallback, useEffect, useMemo, useState } from 'react'
import { cachedGet } from './cache'
import type { Customer, Paged } from './types'

/**
 * Customer list for pickers and the customers screen. Loads up to 200 (enough for a typical cold store) and
 * filters on the phone so search keeps working offline.
 */
export function useCustomers(search: string) {
  const [all, setAll] = useState<Customer[]>([])
  const [stale, setStale] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(false)

  const load = useCallback(async () => {
    setLoading(true)
    try {
      const res = await cachedGet<Paged<Customer>>('/api/customers?pageSize=200')
      setAll(res.data.items)
      setStale(res.stale)
      setError(null)
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Could not load customers')
    } finally {
      setLoading(false)
    }
  }, [])

  useEffect(() => {
    load()
  }, [load])

  const items = useMemo(() => {
    const q = search.trim().toLowerCase()
    if (!q) return all
    return all.filter((c) => [c.name, c.code, c.fatherName, c.village, c.phone].some((v) => v?.toLowerCase().includes(q)))
  }, [all, search])

  return { items, stale, error, loading, reload: load }
}
