export type FacilityType = 'ColdStorage' | 'DryWarehouse' | 'Mixed'

export interface CurrentUser {
  id: string
  email: string
  fullName: string
  tenantId: string | null
  tenantName: string | null
  roles: string[]
  /** Platform portal only: has every right and manages the other admins. */
  isMasterAdmin?: boolean
  /** Platform portal only: what this admin may change. Viewing needs no right. */
  rights?: PlatformRight[] | null
}

export type PlatformRight = 'ManageSubscriptions' | 'RecordPayments' | 'SuspendStores' | 'ManagePlans'

export interface PlatformAdmin {
  id: string
  email: string
  fullName: string
  isMasterAdmin: boolean
  rights: PlatformRight[]
  isActive: boolean
  lastLoginAt: string | null
  createdAt: string
}

export interface PlatformAdminHistory {
  action: string
  name: string
  email: string
  data: string | null
  at: string
  by: string | null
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
  status: GatePassStatus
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

export type GatePassStatus = 'Posted' | 'Cancelled'

export interface LotChamberBalance {
  chamberId: string
  chamberCode: string
  bags: number
  reserved: number
}

export interface Lot {
  id: string
  number: string
  receivedAt: string
  facilityId: string
  facilityCode: string
  customerId: string
  customerName: string
  customerCode: string
  commodityName: string
  seasonName: string
  bagMark: string | null
  bagsReceived: number
  bagsOnHand: number
  bagsReserved: number
  chambers: LotChamberBalance[]
}

export interface OutwardPass {
  id: string
  number: string
  dispatchedAt: string
  facilityId: string
  facilityName: string
  customerId: string
  customerName: string
  customerCode: string
  totalBags: number
  collectedBy: string | null
  collectorCnic: string | null
  vehicleNumber: string | null
  remarks: string | null
  reservationId: string | null
  duesOverridden: boolean
  duesAtIssue: number
  duesOverrideReason: string | null
  status: GatePassStatus
  cancelledAt: string | null
  cancelReason: string | null
  lines: { lotId: string; lotNumber: string; chamberId: string; chamberCode: string; bags: number }[]
  truckLoadId: string | null
  truckLoadNumber: string | null
  /** Season rent on these bags worked out at the gate (decision D1). */
  seasonRentAtIssue?: number
}

export interface TruckLoad {
  id: string
  number: string
  dispatchedAt: string
  facilityId: string
  facilityName: string
  vehicleNumber: string
  collectedBy: string | null
  collectorCnic: string | null
  remarks: string | null
  totalBags: number
  customers: number
  passes: OutwardPass[]
}

export interface TruckLoadSummary {
  id: string
  number: string
  dispatchedAt: string
  facilityName: string
  vehicleNumber: string
  collectedBy: string | null
  customers: number
  totalBags: number
  cancelledPasses: number
}

export type ReservationStatus = 'Active' | 'Fulfilled' | 'Released'

export interface Reservation {
  id: string
  lotId: string
  lotNumber: string
  customerId: string
  customerName: string
  chamberId: string
  chamberCode: string
  bags: number
  heldFor: string | null
  note: string | null
  expiresAt: string | null
  status: ReservationStatus
  createdAt: string
}

export interface CustomerDues {
  customerId: string
  /** What must be paid before any more bags go out: balance plus unbilled season rent, at least 0. */
  outstanding: number
  blocksOutward: boolean
  balance?: number
  unbilledSeasonRent?: number
}

/** What must be paid before particular bags go out (decision D1). */
export interface GateRentQuote {
  /** Ledger balance; negative when paid in advance. */
  balance: number
  earlierSeasonRent: number
  seasonRentOnTheseBags: number
  toCollect: number
}

export type RateBasis = 'PerSeason' | 'PerMonth' | 'PerDay'
export type SeasonalRentDue = 'OnInward' | 'OnOutward'
export type PaymentMethod = 'Cash' | 'BankTransfer' | 'Cheque' | 'JazzCash' | 'Easypaisa'

/** A payment received from a customer (receipt), as the API returns it. */
export interface CustomerPayment {
  id: string
  number: string
  customerId: string
  customerName: string
  customerCode: string
  amount: number
  receivedOn: string
  method: PaymentMethod
  reference: string | null
  notes: string | null
  status: 'Posted' | 'Void'
  voidReason: string | null
}

/** Cash lent to a customer against stored stock. */
export interface CustomerAdvance {
  id: string
  number: string
  customerId: string
  customerName: string
  customerCode: string
  amount: number
  givenOn: string
  method: PaymentMethod
  notes: string | null
  status: 'Posted' | 'Void'
  voidReason: string | null
}

export interface StorageRate {
  id: string
  name: string
  facilityId: string | null
  facilityName: string | null
  commodityId: string | null
  commodityName: string | null
  seasonId: string | null
  seasonName: string | null
  basis: RateBasis
  ratePerBag: number
  effectiveFrom: string
  isActive: boolean
}

export interface InvoiceSummary {
  id: string
  number: string
  customerId: string
  customerName: string
  customerCode: string
  periodStart: string
  periodEnd: string
  issuedOn: string
  total: number
  status: 'Issued' | 'Void'
}

export interface Invoice extends InvoiceSummary {
  customerVillage: string | null
  voidReason: string | null
  lines: { id: string; description: string; basis: RateBasis; quantity: number; rate: number; amount: number; lotId: string | null }[]
}

export interface BillingRunResult {
  periodStart: string
  periodEnd: string
  invoicesCreated: number
  totalBilled: number
  lotsWithoutRate: string[]
  storageChargesDeferred: boolean
  invoices: InvoiceSummary[]
}

export type LedgerEntryType =
  | 'Invoice' | 'InvoiceVoid' | 'Payment' | 'PaymentVoid' | 'Advance' | 'AdvanceVoid'
  | 'CollectionCredit' | 'CollectionReceived' | 'CollectionPaidOut' | 'CollectionVoid' | 'CollectionRecovery' | 'TransferRent'
  | 'StorePurchase' | 'StorePurchasePaidOut' | 'StorePurchaseReversal'

export type ShareHandling = 'CreditToAccount' | 'PaidOut'

export interface Collection {
  id: string
  number: string
  payerName: string
  payerCustomerId: string | null
  amount: number
  receivedOn: string
  method: PaymentMethod
  reference: string | null
  notes: string | null
  status: 'Posted' | 'Void'
  voidReason: string | null
  creditedToAccounts: number
  paidOut: number
  shares: { customerId: string; customerName: string; customerCode: string; amount: number; handling: ShareHandling; paidOutHow: string | null }[]
  voidRecovery?: PaidOutRecovery | null
  voidedAt?: string | null
}

export type PaidOutRecovery = 'FromParties' | 'FromPayer'

export type ReminderStatus = 'Open' | 'Done' | 'Cancelled'

export interface Reminder {
  id: string
  customerId: string
  customerName: string
  customerCode: string
  phone: string | null
  village: string | null
  dueOn: string
  daysOverdue: number
  amount: number | null
  balance: number
  note: string | null
  sourceNumber: string | null
  status: ReminderStatus
}

export interface Statement {
  customerId: string
  customerName: string
  customerCode: string
  openingBalance: number
  closingBalance: number
  lines: { id: string; occurredOn: string; type: LedgerEntryType; documentNumber: string; documentId: string; description: string; debit: number; credit: number; balance: number }[]
}

export interface Receivable {
  customerId: string
  customerName: string
  customerCode: string
  village: string | null
  phone: string | null
  balance: number
  current: number
  days31To60: number
  days61To90: number
  over90: number
  lastPaymentOn: string | null
}

export interface Receivables {
  asOf: string
  totalOwedToUs: number
  totalCreditBalances: number
  customers: Receivable[]
}

export interface DailyMovement {
  day: string
  inwardBags: number
  outwardBags: number
}

export interface TopDebtor {
  customerId: string
  customerName: string
  customerCode: string
  balance: number
}

/** Money fields are null for roles that may not see money. */
export interface Dashboard {
  today: string
  bagsInStore: number
  capacityBags: number
  occupancyPercent: number | null
  inwardBagsToday: number
  outwardBagsToday: number
  inwardBagsThisMonth: number
  outwardBagsThisMonth: number
  customersWithStock: number
  reservedBags: number
  last30Days: DailyMovement[]
  billedThisMonth: number | null
  collectedThisMonth: number | null
  receivables: number | null
  topDebtors: TopDebtor[] | null
}

export interface StockByCustomer {
  customerId: string
  customerName: string
  customerCode: string
  village: string | null
  commodityName: string
  lots: number
  bagsOnHand: number
  bagsReserved: number
}

export type StockMovementType = 'Inward' | 'Outward' | 'TransferIn' | 'TransferOut' | 'Adjustment' | 'InwardReversal' | 'OutwardReversal'

export interface MovementRow {
  occurredAt: string
  type: StockMovementType
  documentNumber: string
  lotNumber: string
  customerName: string
  customerCode: string
  facilityCode: string
  chamberCode: string
  commodityName: string
  bags: number
}

// ---- Platform admin (super admin) ----
export type TenantStatus = 'Trial' | 'Active' | 'PastDue' | 'Suspended' | 'Cancelled'
export type SubscriptionHealth = 'OnTrial' | 'TrialEnded' | 'PaidUp' | 'Overdue' | 'Suspended' | 'Cancelled'

export interface AdminSummary {
  tenants: number
  onTrial: number
  trialEnded: number
  paidUp: number
  overdue: number
  suspended: number
  trialsEndingIn7Days: number
  monthlyRecurringPkr: number
  collectedThisMonthPkr: number
}

export interface AdminTenantRow {
  id: string
  name: string
  slug: string
  city: string | null
  phone: string | null
  planId: string
  planCode: string
  planName: string
  planPricePkr: number
  status: TenantStatus
  health: SubscriptionHealth
  trialEndsAt: string | null
  paidUntil: string | null
  lastPaymentOn: string | null
  users: number
  facilities: number
  bagsInStore: number
  lastLoginAt: string | null
  createdAt: string
}

export interface SubscriptionPayment {
  id: string
  amount: number
  paidOn: string
  method: PaymentMethod
  reference: string | null
  months: number
  coversFrom: string
  coversTo: string
  notes: string | null
  recordedAt: string
}

export interface AdminTenantDetail {
  tenant: AdminTenantRow
  ownerName: string | null
  ownerEmail: string | null
  suspendedReason: string | null
  usage: { item: string; used: number; max: number }[]
  payments: SubscriptionPayment[]
  history: { action: string; reason: string | null; data: string | null; at: string; by: string | null }[]
}

export interface AdminPlan {
  id: string
  code: string
  name: string
  maxFacilities: number
  maxChambers: number
  maxUsers: number
  monthlyPricePkr: number
  isActive: boolean
  tenants: number
}

// ---- Staff, seasons, audit ----
export type TenantRole = 'Owner' | 'Admin' | 'Manager' | 'Accountant' | 'Operator'

export interface StaffUser {
  id: string
  email: string
  fullName: string
  phone: string | null
  isActive: boolean
  roles: TenantRole[]
  lastLoginAt: string | null
}

export interface Season {
  id: string
  name: string
  startsOn: string
  endsOn: string
  isClosed: boolean
}

export interface AuditEntry {
  id: string
  at: string
  action: string
  entityType: string
  entityId: string
  userId: string | null
  userName: string | null
  reason: string | null
  data: string | null
}

// ---- In-store sales, chamber moves, stock counts ----
export type TransferRentPayer = 'Buyer' | 'Seller'

export interface OwnershipTransfer {
  id: string
  number: string
  transferredAt: string
  facilityId: string
  facilityName: string
  fromCustomerId: string
  fromCustomerName: string
  fromCustomerCode: string
  toCustomerId: string
  toCustomerName: string
  toCustomerCode: string
  rentPaidBy: TransferRentPayer
  agreedPrice: number | null
  remarks: string | null
  duesOverridden: boolean
  duesAtIssue: number
  duesOverrideReason: string | null
  status: GatePassStatus
  cancelledAt: string | null
  cancelReason: string | null
  totalBags: number
  lines: { fromLotId: string; fromLotNumber: string; toLotId: string; toLotNumber: string; chamberId: string; chamberCode: string; bags: number }[]
  seasonRentAtIssue?: number
  /** The store itself bought the bags for cash (A47). */
  isStorePurchase?: boolean
  /** Cash handed to the seller: the price less what they owed. */
  cashPaidOut?: number
}

export interface ChamberMove {
  id: string
  number: string
  movedAt: string
  lotId: string
  lotNumber: string
  customerId: string
  customerName: string
  fromChamberId: string
  fromChamberCode: string
  toChamberId: string
  toChamberCode: string
  bags: number
  remarks: string | null
}

export interface StockCount {
  id: string
  number: string
  countedAt: string
  lotId: string
  lotNumber: string
  customerId: string
  customerName: string
  chamberId: string
  chamberCode: string
  bookBags: number
  countedBags: number
  difference: number
  reason: string
  countedBy: string | null
}
