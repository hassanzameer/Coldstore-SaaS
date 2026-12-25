import { useState, type FormEvent } from 'react'
import { Link, Navigate, useNavigate } from 'react-router-dom'
import { api, ApiError } from '../api/client'
import { useAuth } from '../auth/useAuth'
import { LanguageToggle } from '../components/LanguageToggle'
import { Picture } from '../components/Picture'
import { useT } from '../i18n/useT'

/** Self-service sign-up: creates the cold store (Starter plan, 30-day trial) and its owner, then signs in. */
export function RegisterPage() {
  const { user, login } = useAuth()
  const { t } = useT()
  const navigate = useNavigate()
  const [form, setForm] = useState({ businessName: '', ownerName: '', email: '', password: '', phone: '', city: '' })
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  if (user) return <Navigate to="/" replace />
  const set = (k: keyof typeof form) => (e: React.ChangeEvent<HTMLInputElement>) => setForm({ ...form, [k]: e.target.value })

  async function onSubmit(e: FormEvent) {
    e.preventDefault()
    setBusy(true)
    setError(null)
    try {
      const email = form.email.trim()
      await api('/api/auth/register', {
        method: 'POST',
        body: JSON.stringify({ ...form, email, phone: form.phone || null, city: form.city || null }),
      })
      await login(email, form.password)
      navigate('/facilities', { replace: true })
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t('Could not reach the server. Check your connection.'))
    } finally {
      setBusy(false)
    }
  }

  return (
    <main className="login">
      <form className="card login-card" onSubmit={onSubmit} aria-labelledby="register-title">
        <Picture name="cold-store" className="login-scene" />
        <div className="row">
          <div className="brand"><span className="brand-mark" aria-hidden>❄</span><span>ColdStore</span></div>
          <LanguageToggle />
        </div>
        <h1 id="register-title">{t('Start your free trial')}</h1>
        <p className="muted">{t('30 days free. Set up your cold store, chambers and staff after signing up.')}</p>
        <label>{t('Cold store name')}<input required minLength={2} value={form.businessName} onChange={set('businessName')} /></label>
        <label>{t('Your name')}<input required minLength={2} autoComplete="name" value={form.ownerName} onChange={set('ownerName')} /></label>
        <label>{t('Email')}<input type="email" required autoComplete="username" value={form.email} onChange={set('email')} /></label>
        <label>{t('Password')}<input type="password" required minLength={8} autoComplete="new-password" value={form.password} onChange={set('password')} /></label>
        <label>{t('Phone (optional)')}<input type="tel" autoComplete="tel" value={form.phone} onChange={set('phone')} placeholder="+92 300 1234567" /></label>
        <label>{t('City (optional)')}<input value={form.city} onChange={set('city')} /></label>
        {error && <p role="alert" className="error">{error}</p>}
        <button type="submit" className="primary" disabled={busy}>{busy ? t('Creating your account…') : t('Create account')}</button>
        <p className="hint">{t('Already have an account?')} <Link to="/login">{t('Sign in')}</Link></p>
      </form>
    </main>
  )
}
