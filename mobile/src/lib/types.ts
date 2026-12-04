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
  type: 'ColdStorage' | 'DryWarehouse' | 'Mixed'
  city: string | null
  isActive: boolean
  chamberCount: number
  capacityBags: number
}
