import { NavLink, Outlet } from 'react-router-dom'
import { useAuth } from '../auth/useAuth'
import { LanguageToggle } from './LanguageToggle'
import { useT } from '../i18n/useT'

export function Layout() {
  const { user, logout, hasRole } = useAuth()
  const { t } = useT()
  const money = hasRole('Owner', 'Admin', 'Manager', 'Accountant')
  const platform = hasRole('SuperAdmin')
  return (
    <div className="shell">
      <header className="topbar">
        <div className="brand">
          <span className="brand-mark" aria-hidden>❄</span>
          <span>ColdStore</span>
          {user?.tenantName && <span className="tenant">{user.tenantName}</span>}
          {platform && <span className="tenant">Platform admin</span>}
        </div>
        {platform ? (
          <nav>
            <NavLink to="/" end>Cold stores</NavLink>
            <NavLink to="/admin/plans">Plans</NavLink>
          </nav>
        ) : (
        <nav>
          <NavLink to="/" end>{t('Dashboard')}</NavLink>
          <NavLink to="/inward">{t('Inward')}</NavLink>
          <NavLink to="/outward">{t('Outward')}</NavLink>
          <NavLink to="/inventory">{t('Inventory')}</NavLink>
          <NavLink to="/stock">{t('Stock in store')}</NavLink>
          <NavLink to="/reports">{t('Reports')}</NavLink>
          {money && <NavLink to="/billing">{t('Billing')}</NavLink>}
          {money && <NavLink to="/accounts">{t('Accounts')}</NavLink>}
          {money && <NavLink to="/collections">{t('Cheques')}</NavLink>}
          <NavLink to="/customers">{t('Customers')}</NavLink>
          <NavLink to="/facilities">{t('Facilities')}</NavLink>
          <NavLink to="/setup">{t('Setup')}</NavLink>
        </nav>
        )}
        <div className="user">
          <LanguageToggle />
          <span>{user?.fullName}</span>
          <button className="link" onClick={logout}>{t('Sign out')}</button>
        </div>
      </header>
      <main className="content">
        <Outlet />
      </main>
    </div>
  )
}
