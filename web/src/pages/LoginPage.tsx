import { useState, type FormEvent } from 'react'
import { Link, Navigate, useLocation, useNavigate } from 'react-router-dom'
import { ApiError } from '../api/client'
import { useAuth } from '../auth/useAuth'
import { LanguageToggle } from '../components/LanguageToggle'
import { Picture } from '../components/Picture'
import { useT } from '../i18n/useT'

// The demo login is only seeded on local and staging setups; don't advertise it on a real server.
const isLocal = ['localhost', '127.0.0.1'].includes(window.location.hostname)

export function LoginPage() {
  const { user, login } = useAuth()
  const { t } = useT()
  const navigate = useNavigate()
  const location = useLocation()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  if (user) return <Navigate to="/" replace />

  async function onSubmit(e: FormEvent) {
    e.preventDefault()
    setBusy(true)
    setError(null)
    try {
      await login(email.trim(), password)
      const from = (location.state as { from?: string } | null)?.from ?? '/'
      navigate(from, { replace: true })
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t('Could not reach the server. Check your connection.'))
    } finally {
      setBusy(false)
    }
  }

  return (
    <main className="login">
      <form className="card login-card" onSubmit={onSubmit} aria-labelledby="login-title">
        <Picture name="cold-store" className="login-scene" />
        <div className="row">
          <div className="brand">
            <span className="brand-mark" aria-hidden>❄</span>
            <span>ColdStore</span>
          </div>
          <LanguageToggle />
        </div>
        <h1 id="login-title">{t('Sign in')}</h1>
        <label>
          {t('Email')}
          <input type="email" autoComplete="username" required value={email} onChange={(e) => setEmail(e.target.value)} />
        </label>
        <label>
          {t('Password')}
          <input type="password" autoComplete="current-password" required value={password} onChange={(e) => setPassword(e.target.value)} />
        </label>
        {error && <p role="alert" className="error">{error}</p>}
        <button type="submit" className="primary" disabled={busy}>
          {busy ? t('Signing in…') : t('Sign in')}
        </button>
        {isLocal && <p className="hint">{t('Demo')}: owner@demo.pk / Demo@12345</p>}
        <p className="hint">{t('New cold store?')} <Link to="/register">{t('Start a free trial')}</Link></p>
      </form>
    </main>
  )
}
