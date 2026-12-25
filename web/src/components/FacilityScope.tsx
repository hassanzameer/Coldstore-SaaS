import { useCallback, useMemo, useState, type ReactNode } from 'react'
import { FacilityScopeContext } from './facilityScopeContext'

const key = (tenantId: string | null | undefined) => `coldstore.facility.${tenantId ?? 'none'}`

export function FacilityScopeProvider({ tenantId, children }: { tenantId: string | null | undefined; children: ReactNode }) {
  const [facilityId, setState] = useState<string | null>(() => {
    try {
      return localStorage.getItem(key(tenantId)) || null
    } catch {
      return null
    }
  })
  const setFacilityId = useCallback((id: string | null) => {
    try {
      if (id) localStorage.setItem(key(tenantId), id)
      else localStorage.removeItem(key(tenantId))
    } catch {
      /* private mode: keep the choice for this visit only */
    }
    setState(id)
  }, [tenantId])
  const value = useMemo(() => ({ facilityId, setFacilityId }), [facilityId, setFacilityId])
  return <FacilityScopeContext.Provider value={value}>{children}</FacilityScopeContext.Provider>
}

