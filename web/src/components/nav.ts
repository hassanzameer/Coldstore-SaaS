import type { IconName } from './Icon'

/** Roles that see money: billing, accounts and cheques (matches the API's Cashiers policy). */
export const MONEY_ROLES = ['Owner', 'Admin', 'Manager', 'Accountant']

export interface NavItem {
  to: string
  label: string
  icon: IconName
  /** Other paths that belong to this item, so it stays highlighted on its sub-pages. */
  also?: string[]
  roles?: string[]
  /** Platform portal: only master admins see it. */
  masterOnly?: boolean
}

export interface NavGroup {
  label: string
  items: NavItem[]
}

/** The tenant app's sidebar. Every destination of the old top bar is here, unchanged, grouped by what people do. */
export const tenantNav: NavGroup[] = [
  { label: 'Overview', items: [{ to: '/', label: 'Dashboard', icon: 'dashboard' }] },
  {
    label: 'Operations',
    items: [
      { to: '/inward', label: 'Inward', icon: 'inward' },
      { to: '/outward', label: 'Outward', icon: 'outward', also: ['/reservations'] },
    ],
  },
  {
    label: 'Inventory',
    items: [
      { to: '/inventory', label: 'Inventory', icon: 'inventory' },
      { to: '/stock', label: 'Stock in store', icon: 'stock' },
    ],
  },
  {
    label: 'Business',
    items: [
      { to: '/customers', label: 'Customers', icon: 'customers' },
      { to: '/accounts', label: 'Accounts', icon: 'accounts', also: ['/customers/'], roles: MONEY_ROLES },
      { to: '/billing', label: 'Billing', icon: 'billing', also: ['/invoices', '/rates'], roles: MONEY_ROLES },
      { to: '/collections', label: 'Cheques', icon: 'cheques', roles: MONEY_ROLES },
    ],
  },
  { label: 'Analytics', items: [{ to: '/reports', label: 'Reports', icon: 'reports' }] },
  {
    label: 'Administration',
    items: [
      { to: '/facilities', label: 'Facilities', icon: 'facilities' },
      { to: '/setup', label: 'Setup', icon: 'setup' },
    ],
  },
]

export const platformNav: NavGroup[] = [
  {
    label: 'Platform',
    items: [
      { to: '/', label: 'Cold stores', icon: 'facilities', also: ['/admin/tenants'] },
      { to: '/admin/plans', label: 'Plans', icon: 'plans' },
      { to: '/admin/admins', label: 'Admins', icon: 'customers', masterOnly: true },
    ],
  },
]

/** Shortcuts the header search offers besides the sidebar pages. */
export const tenantActions: NavItem[] = [
  { to: '/inward/new', label: 'New inward pass', icon: 'inward', roles: ['Owner', 'Admin', 'Manager', 'Operator'] },
  { to: '/outward/new', label: 'New outward pass', icon: 'outward', roles: ['Owner', 'Admin', 'Manager', 'Operator'] },
  { to: '/outward/truck', label: 'Truck with several customers', icon: 'truck', roles: ['Owner', 'Admin', 'Manager', 'Operator'] },
  { to: '/reservations', label: 'Reservations', icon: 'outward' },
  { to: '/rates', label: 'Storage rates', icon: 'billing', roles: MONEY_ROLES },
  { to: '/stock/sales', label: 'Sold in store', icon: 'stock' },
  { to: '/stock/moves', label: 'Chamber moves', icon: 'stock' },
  { to: '/stock/counts', label: 'Stock counts', icon: 'stock' },
  { to: '/setup/staff', label: 'Staff', icon: 'customers', roles: ['Owner', 'Admin'] },
  { to: '/setup/commodities', label: 'Commodities', icon: 'setup', roles: ['Owner', 'Admin', 'Manager'] },
  { to: '/setup/seasons', label: 'Seasons', icon: 'calendar' },
  { to: '/setup/audit', label: 'Audit log', icon: 'setup', roles: ['Owner', 'Admin'] },
  { to: '/setup/account', label: 'My password', icon: 'lock' },
]

/** True when `pathname` is this item's page or one of its sub-pages. */
export function isActive(item: NavItem, pathname: string) {
  const under = (p: string) => (p === '/' ? pathname === '/' : pathname === p || pathname.startsWith(p.endsWith('/') ? p : `${p}/`))
  if (item.to === '/customers' && /^\/customers\/[^/]+\/account/.test(pathname)) return false
  return under(item.to) || (item.also ?? []).some(under)
}
