import { createContext, useContext } from 'react'

/**
 * Which cold store the person is looking at: one facility, or all of them (null). Chosen in the header, remembered per
 * store on this device, and read by the dashboard. Works without a provider (all facilities), so pages render the same in tests.
 */
interface FacilityScopeState {
  facilityId: string | null
  setFacilityId: (id: string | null) => void
}

export const FacilityScopeContext = createContext<FacilityScopeState>({ facilityId: null, setFacilityId: () => {} })

export const useFacilityScope = () => useContext(FacilityScopeContext)
