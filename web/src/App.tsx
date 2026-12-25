import type { ReactNode } from 'react'
import { Navigate, Route, Routes, useLocation } from 'react-router-dom'
import { useAuth } from './auth/useAuth'
import { Layout } from './components/Layout'
import { CustomersPage } from './pages/CustomersPage'
import { DashboardPage } from './pages/DashboardPage'
import { FacilitiesPage } from './pages/FacilitiesPage'
import { InventoryPage } from './pages/InventoryPage'
import { InwardPassesPage } from './pages/InwardPassesPage'
import { NewInwardPassPage } from './pages/NewInwardPassPage'
import { NewOutwardPassPage } from './pages/NewOutwardPassPage'
import { OutwardPassesPage } from './pages/OutwardPassesPage'
import { ReservationsPage } from './pages/ReservationsPage'
import { BillingPage } from './pages/BillingPage'
import { CustomerAccountPage } from './pages/CustomerAccountPage'
import { InvoicePage } from './pages/InvoicePage'
import { RatesPage } from './pages/RatesPage'
import { ReceivablesPage } from './pages/ReceivablesPage'
import { LoginPage } from './pages/LoginPage'
import { ReportsPage } from './pages/ReportsPage'
import { RegisterPage } from './pages/RegisterPage'
import { AdminAccountsPage } from './pages/admin/AdminAccountsPage'
import { AccountPage } from './pages/setup/AccountPage'
import { AdminPlansPage } from './pages/admin/AdminPlansPage'
import { AdminTenantPage } from './pages/admin/AdminTenantPage'
import { AdminTenantsPage } from './pages/admin/AdminTenantsPage'
import { CollectionsPage } from './pages/CollectionsPage'
import { NewTruckLoadPage } from './pages/NewTruckLoadPage'
import { SetupPage } from './pages/setup/SetupPage'
import { StockToolsPage } from './pages/StockToolsPage'
import { PrintSlipPage } from './pages/PrintSlipPage'

function RequireAuth({ children }: { children: ReactNode }) {
  const { user } = useAuth()
  const location = useLocation()
  if (!user) return <Navigate to="/login" replace state={{ from: location.pathname }} />
  return children
}

export default function App() {
  const { hasRole, user } = useAuth()
  // The platform operator has no cold store of their own: they get the admin portal instead of the tenant app.
  if (hasRole('SuperAdmin'))
    return (
      <Routes>
        <Route path="/login" element={<LoginPage />} />
        <Route element={<RequireAuth><Layout /></RequireAuth>}>
          <Route index element={<AdminTenantsPage />} />
          <Route path="/admin/tenants/:id" element={<AdminTenantPage />} />
          <Route path="/admin/plans" element={<AdminPlansPage />} />
          {user?.isMasterAdmin && <Route path="/admin/admins" element={<AdminAccountsPage />} />}
          <Route path="/admin/password" element={<AccountPage />} />
        </Route>
        <Route path="*" element={<Navigate to="/" replace />} />
      </Routes>
    )
  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />
      <Route path="/register" element={<RegisterPage />} />
      <Route
        element={
          <RequireAuth>
            <Layout />
          </RequireAuth>
        }
      >
        <Route index element={<DashboardPage />} />
        <Route path="/inward" element={<InwardPassesPage />} />
        <Route path="/inward/new" element={<NewInwardPassPage />} />
        <Route path="/outward" element={<OutwardPassesPage />} />
        <Route path="/outward/new" element={<NewOutwardPassPage />} />
        <Route path="/outward/truck" element={<NewTruckLoadPage />} />
        <Route path="/collections" element={<CollectionsPage />} />
        <Route path="/reservations" element={<ReservationsPage />} />
        <Route path="/billing" element={<BillingPage />} />
        <Route path="/invoices/:id" element={<InvoicePage />} />
        <Route path="/rates" element={<RatesPage />} />
        <Route path="/accounts" element={<ReceivablesPage />} />
        <Route path="/customers/:id/account" element={<CustomerAccountPage />} />
        <Route path="/inventory" element={<InventoryPage />} />
        <Route path="/reports" element={<ReportsPage />} />
        <Route path="/customers" element={<CustomersPage />} />
        <Route path="/facilities" element={<FacilitiesPage />} />
        <Route path="/stock/*" element={<StockToolsPage />} />
        <Route path="/setup/*" element={<SetupPage />} />
        <Route path="/print/:kind/:id" element={<PrintSlipPage />} />
      </Route>
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  )
}
