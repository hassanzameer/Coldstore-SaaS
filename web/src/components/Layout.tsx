import { useEffect, useState } from 'react'
import { Link, Outlet, useLocation } from 'react-router-dom'
import { useAuth } from '../auth/useAuth'
import { useT } from '../i18n/useT'
import { FacilityScopeProvider } from './FacilityScope'
import { FacilitySelector } from './FacilitySelector'
import { HeaderSearch } from './HeaderSearch'
import { Icon } from './Icon'
import { LanguageToggle } from './LanguageToggle'
import { isActive, platformNav, tenantNav, type NavGroup } from './nav'
import { Notifications } from './Notifications'
import { UserMenu } from './UserMenu'

const COLLAPSED_KEY = 'coldstore.sidebar.collapsed'

/**
 * The signed-in shell: a grouped sidebar (collapsible on desktop, a drawer on phones and tablets) and a compact header
 * with the cold store selector, search, notifications, language and the user menu. Pages render in the main area.
 */
export function Layout() {
  const { user, hasRole } = useAuth()
  const { t } = useT()
  const { pathname } = useLocation()
  const platform = hasRole('SuperAdmin')
  const [collapsed, setCollapsed] = useState(() => {
    try { return localStorage.getItem(COLLAPSED_KEY) === '1' } catch { return false }
  })
  const [drawer, setDrawer] = useState(false)

  useEffect(() => {
    if (!drawer) return
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') setDrawer(false) }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [drawer])

  function toggleCollapsed() {
    const next = !collapsed
    try { localStorage.setItem(COLLAPSED_KEY, next ? '1' : '0') } catch { /* keep for this visit */ }
    setCollapsed(next)
  }

  const groups: NavGroup[] = (platform ? platformNav : tenantNav)
    .map((g) => ({ ...g, items: g.items.filter((i) => (!i.roles || hasRole(...i.roles)) && (!i.masterOnly || user?.isMasterAdmin)) }))
    .filter((g) => g.items.length > 0)

  return (
    <FacilityScopeProvider tenantId={user?.tenantId}>
      <div className={`app${collapsed ? ' collapsed' : ''}${drawer ? ' drawer-open' : ''}`}>
        <aside className="sidebar" aria-label={t('Main menu')}>
          <div className="sidebar-brand">
            <Link to="/" className="brand" onClick={() => setDrawer(false)}>
              <span className="brand-mark" aria-hidden><Icon name="snowflake" /></span>
              <span className="brand-text">
                <span className="brand-name">ColdStore</span>
                <span className="brand-tenant">{platform ? t('Platform admin') : user?.tenantName}</span>
              </span>
            </Link>
            <button type="button" className="icon-button drawer-close" onClick={() => setDrawer(false)} aria-label={t('Close menu')}>
              <Icon name="close" />
            </button>
          </div>
          <nav className="sidebar-nav">
            {groups.map((g) => (
              <div key={g.label} className="nav-group">
                <p className="nav-group-label">{t(g.label)}</p>
                <ul>
                  {g.items.map((item) => {
                    const active = isActive(item, pathname)
                    return (
                      <li key={item.to}>
                        <Link to={item.to} className={active ? 'nav-item active' : 'nav-item'} aria-current={active ? 'page' : undefined}
                          title={collapsed ? t(item.label) : undefined} onClick={() => setDrawer(false)}>
                          <Icon name={item.icon} className="nav-icon" />
                          <span className="nav-label">{t(item.label)}</span>
                        </Link>
                      </li>
                    )
                  })}
                </ul>
              </div>
            ))}
          </nav>
          <div className="sidebar-foot">
            <button type="button" className="nav-item collapse-toggle" onClick={toggleCollapsed} aria-pressed={collapsed}
              title={collapsed ? t('Expand Menu') : undefined}>
              <Icon name={collapsed ? 'chevronsEnd' : 'chevronsStart'} className="nav-icon" />
              <span className="nav-label">{collapsed ? t('Expand Menu') : t('Collapse Menu')}</span>
            </button>
          </div>
        </aside>
        <div className="scrim" onClick={() => setDrawer(false)} aria-hidden />

        <div className="main">
          <header className="appbar">
            <button type="button" className="icon-button menu-button" onClick={() => setDrawer(true)} aria-label={t('Open menu')} aria-expanded={drawer}>
              <Icon name="menu" />
            </button>
            {!platform && <FacilitySelector />}
            <HeaderSearch platform={platform} />
            <div className="appbar-end">
              <LanguageToggle />
              {!platform && <Notifications />}
              <UserMenu />
            </div>
          </header>
          <main className="content">
            <Outlet />
          </main>
        </div>
      </div>
    </FacilityScopeProvider>
  )
}
