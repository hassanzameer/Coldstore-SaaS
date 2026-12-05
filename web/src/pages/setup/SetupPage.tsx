import { NavLink, Navigate, Route, Routes } from 'react-router-dom'
import { useAuth } from '../../auth/useAuth'
import { useT } from '../../i18n/useT'
import { AuditPage } from './AuditPage'
import { CommoditiesPage } from './CommoditiesPage'
import { SeasonsPage } from './SeasonsPage'
import { StaffPage } from './StaffPage'
import { AccountPage } from './AccountPage'

/** Store setup: everything a new cold store needs before its first gate pass, without a developer. */
export function SetupPage() {
  const { t } = useT()
  const { hasRole } = useAuth()
  const admin = hasRole('Owner', 'Admin')
  const manager = admin || hasRole('Manager')
  return (
    <section>
      <header className="page-header">
        <h1>{t('Setup')}</h1>
        <p className="muted">{t('Staff, commodities, seasons and the audit log. Facilities and chambers are under Facilities.')}</p>
      </header>
      <nav className="tabs" aria-label={t('Setup')}>
        {admin && <NavLink className="tab" to="/setup/staff">{t('Staff')}</NavLink>}
        {manager && <NavLink className="tab" to="/setup/commodities">{t('Commodities')}</NavLink>}
        <NavLink className="tab" to="/setup/seasons">{t('Seasons')}</NavLink>
        {admin && <NavLink className="tab" to="/setup/audit">{t('Audit log')}</NavLink>}
        <NavLink className="tab" to="/setup/account">{t('My password')}</NavLink>
      </nav>
      <Routes>
        <Route index element={<Navigate to={admin ? 'staff' : manager ? 'commodities' : 'seasons'} replace />} />
        {admin && <Route path="staff" element={<StaffPage />} />}
        {manager && <Route path="commodities" element={<CommoditiesPage />} />}
        <Route path="seasons" element={<SeasonsPage />} />
        {admin && <Route path="audit" element={<AuditPage />} />}
        <Route path="account" element={<AccountPage />} />
        <Route path="*" element={<Navigate to="/setup" replace />} />
      </Routes>
    </section>
  )
}
