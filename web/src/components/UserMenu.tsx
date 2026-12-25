import { useCallback, useRef, useState } from 'react'
import { Link } from 'react-router-dom'
import { useAuth } from '../auth/useAuth'
import { useT } from '../i18n/useT'
import { useDismiss } from '../lib/useDismiss'
import { useTheme } from '../lib/theme'
import { Icon } from './Icon'

const initials = (name: string) => name.split(/\s+/).filter(Boolean).slice(0, 2).map((w) => w[0]!.toUpperCase()).join('')

/** The signed-in person: name and role, with their password page and sign out. */
export function UserMenu() {
  const { user, logout, hasRole } = useAuth()
  const { t } = useT()
  const { theme, setTheme } = useTheme()
  const [open, setOpen] = useState(false)
  const ref = useRef<HTMLDivElement>(null)
  const close = useCallback(() => setOpen(false), [])
  useDismiss(ref, open, close)
  if (!user) return null
  const platform = hasRole('SuperAdmin')
  const role = platform ? (user.isMasterAdmin ? 'Master admin' : 'Admin') : user.roles[0]
  return (
    <div className="popover-anchor" ref={ref}>
      <button type="button" className="user-button" aria-haspopup="menu" aria-expanded={open} onClick={() => setOpen(!open)}>
        <span className="avatar" aria-hidden>{initials(user.fullName) || '?'}</span>
        <span className="user-text">
          <span className="user-name">{user.fullName}</span>
          {role && <span className="user-role">{t(role)}</span>}
        </span>
        <Icon name="chevronDown" className="user-chevron" />
      </button>
      {open && (
        <div className="popover user-popover" role="menu">
          <div className="popover-head">
            <strong>{user.fullName}</strong>
            <span className="muted">{user.email}</span>
            {user.tenantName && <span className="muted">{user.tenantName}</span>}
          </div>
          <Link role="menuitem" className="popover-item" to={platform ? '/admin/password' : '/setup/account'} onClick={close}><Icon name="lock" />{t('My password')}</Link>
          <button type="button" role="menuitemcheckbox" aria-checked={theme === 'dark'} className="popover-item" onClick={() => setTheme(theme === 'dark' ? 'light' : 'dark')}>
            <Icon name={theme === 'dark' ? 'sun' : 'moon'} />{theme === 'dark' ? t('Light mode') : t('Dark mode')}
          </button>
          <button type="button" role="menuitem" className="popover-item" onClick={() => { close(); logout() }}><Icon name="logout" />{t('Sign out')}</button>
        </div>
      )}
    </div>
  )
}
