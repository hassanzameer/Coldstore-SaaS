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

export interface Paged<T> {
  items: T[]
  page: number
  pageSize: number
  total: number
}

export interface Customer {
  id: string
  code: string
  name: string
  fatherName: string | null
  village: string | null
  phone: string | null
}

export interface Commodity {
  id: string
  name: string
  variety: string | null
}

export interface ChamberOccupancy {
  chamberId: string
  code: string
  name: string
  capacityBags: number
  occupiedBags: number
  freeBags: number
  percent: number | null
}

export interface FacilityOccupancy {
  facilityId: string
  name: string
  code: string
  capacityBags: number
  occupiedBags: number
  percent: number | null
  chambers: ChamberOccupancy[]
}

export interface InwardPass {
  id: string
  number: string
  totalBags: number
  customerName: string
}
