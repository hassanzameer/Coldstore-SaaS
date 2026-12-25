import { useQuery } from '@tanstack/react-query'
import { useEffect } from 'react'
import { api } from '../api/client'
import type { Facility } from '../api/types'
import { useT } from '../i18n/useT'
import { useFacilityScope } from './facilityScopeContext'
import { Icon } from './Icon'

/** Picks which cold store the dashboard shows. Hidden until the store has a facility; "All" when it has more than one. */
export function FacilitySelector() {
  const { t } = useT()
  const { facilityId, setFacilityId } = useFacilityScope()
  const facilities = useQuery({ queryKey: ['facilities'], queryFn: () => api<Facility[]>('/api/facilities') })
  const active = (facilities.data ?? []).filter((f) => f.isActive)
  const known = facilityId != null && active.some((f) => f.id === facilityId)

  // A remembered facility that was deactivated or belongs to another store falls back to all.
  useEffect(() => {
    if (facilities.data && facilityId && !known) setFacilityId(null)
  }, [facilities.data, facilityId, known, setFacilityId])

  if (active.length === 0) return null
  return (
    <label className="facility-select">
      <Icon name="facilities" className="facility-select-icon" />
      <span className="sr-only">{t('Cold store')}</span>
      <select value={known ? facilityId! : ''} onChange={(e) => setFacilityId(e.target.value || null)}>
        {active.length > 1 && <option value="">{t('All cold stores')}</option>}
        {active.length === 1 && <option value="">{active[0].name}</option>}
        {active.length > 1 && active.map((f) => <option key={f.id} value={f.id}>{f.name}</option>)}
      </select>
      <Icon name="chevronDown" className="facility-select-chevron" />
    </label>
  )
}
