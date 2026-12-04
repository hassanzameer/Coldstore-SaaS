export type FacilityType = 'ColdStorage' | 'DryWarehouse' | 'Mixed'

export interface CurrentUser {
  id: string
  email: string
  fullName: string
  tenantId: string | null
  tenantName: string | null
  roles: string[]
}

export interface AuthResponse {
  accessToken: string
  expiresAt: string
  user: CurrentUser
}

export interface Facility {
  id: string
  name: string
  code: string
  type: FacilityType
  city: string | null
  address: string | null
  phone: string | null
  isActive: boolean
  chamberCount: number
  capacityBags: number
}

export interface Chamber {
  id: string
  facilityId: string
  name: string
  code: string
  capacityBags: number
  capacityKg: number
  targetTempMinC: number | null
  targetTempMaxC: number | null
  isActive: boolean
}

export interface PlanUsage {
  plan: { code: string; name: string; maxFacilities: number; maxChambers: number; maxUsers: number; monthlyPricePkr: number }
  facilities: number
  chambers: number
  users: number
}
