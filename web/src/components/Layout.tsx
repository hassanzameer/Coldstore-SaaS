import { NavLink, Outlet } from 'react-router-dom'
import { useAuth } from '../auth/useAuth'

export function Layout() {
  const { user, logout } = useAuth()
  return (
    <div className="shell">
      <header className="topbar">
        <div className="brand">
          <span className="brand-mark" aria-hidden>❄</span>
          <span>ColdStore</span>
          {user?.tenantName && <span className="tenant">{user.tenantName}</span>}
        </div>
        <nav>
          <NavLink to="/" end>Dashboard</NavLink>
          <NavLink to="/inward">Inward</NavLink>
          <NavLink to="/outward">Outward</NavLink>
          <NavLink to="/reservations">Reservations</NavLink>
          <NavLink to="/inventory">Inventory</NavLink>
          <NavLink to="/customers">Customers</NavLink>
          <NavLink to="/facilities">Facilities</NavLink>
        </nav>
        <div className="user">
          <span>{user?.fullName}</span>
          <button className="link" onClick={logout}>Sign out</button>
        </div>
      </header>
      <main className="content">
        <Outlet />
      </main>
    </div>
  )
}
