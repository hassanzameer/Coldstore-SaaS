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

export interface Paged<T> {
  items: T[]
  page: number
  pageSize: number
  total: number
}

export type CustomerType = 'Farmer' | 'Trader' | 'Company'

export interface Customer {
  id: string
  code: string
  name: string
  nameUr: string | null
  fatherName: string | null
  cnic: string | null
  phone: string | null
  village: string | null
  city: string | null
  type: CustomerType
  isActive: boolean
}

export interface Commodity {
  id: string
  name: string
  nameUr: string | null
  variety: string | null
  defaultBagWeightKg: number
  isActive: boolean
}

export interface ChamberOccupancy {
  chamberId: string
  facilityId: string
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
  receivedAt: string
  facilityId: string
  facilityName: string
  customerId: string
  customerName: string
  customerCode: string
  commodityName: string
  seasonName: string
  lotId: string
  totalBags: number
  vehicleNumber: string | null
  bagMark: string | null
  remarks: string | null
  lines: { chamberId: string; chamberCode: string; bags: number }[]
}

export interface ChamberInventory {
  chamberId: string
  code: string
  name: string
  capacityBags: number
  occupiedBags: number
  percent: number | null
  lots: {
    lotId: string
    lotNumber: string
    customerId: string
    customerName: string
    customerCode: string
    commodityName: string
    bagMark: string | null
    bags: number
  }[]
}
