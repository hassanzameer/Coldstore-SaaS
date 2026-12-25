import { useMutation } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { api } from '../../api/client'
import { useT } from '../../i18n/useT'

export function AccountPage() {
  const { t } = useT()
  const [current, setCurrent] = useState('')
  const [next, setNext] = useState('')
  const [repeat, setRepeat] = useState('')
  const change = useMutation({
    mutationFn: () => api('/api/auth/change-password', { method: 'POST', body: JSON.stringify({ currentPassword: current, newPassword: next }) }),
    onSuccess: () => { setCurrent(''); setNext(''); setRepeat('') },
  })
  const mismatch = repeat.length > 0 && next !== repeat
  const tooShort = next.length > 0 && next.length < 8
  function submit(e: FormEvent) {
    e.preventDefault()
    change.mutate()
  }
  function reset() {
    setCurrent(''); setNext(''); setRepeat('')
    change.reset()
  }
  const field = (label: string, value: string, set: (v: string) => void, auto: string, extra?: { minLength?: number; invalid?: boolean }) => (
    <input required type="password" className="soft-input" placeholder={label} aria-label={label} autoComplete={auto}
      minLength={extra?.minLength} aria-invalid={extra?.invalid || undefined} value={value} onChange={(e) => set(e.target.value)} />
  )
  return (
    <form className="card password-card" onSubmit={submit} aria-labelledby="pw-title">
      <h2 id="pw-title">{t('Change Password')}</h2>
      <div className="password-fields">
        {field(t('Current Password'), current, setCurrent, 'current-password')}
        {field(t('New Password'), next, setNext, 'new-password', { minLength: 8, invalid: tooShort })}
        {tooShort && <span className="field-hint">{t('At least 8 characters.')}</span>}
        {field(t('Confirm New Password'), repeat, setRepeat, 'new-password', { invalid: mismatch })}
        {mismatch && <span className="error field-hint">{t('The two new passwords differ.')}</span>}
      </div>
      {change.isError && <p role="alert" className="error">{change.error.message}</p>}
      {change.isSuccess && <p role="status" className="success">{t('Password changed.')}</p>}
      <div className="password-actions">
        <button type="button" className="secondary" onClick={reset}>{t('Reset')}</button>
        <button type="submit" className="primary" disabled={mismatch || next.length < 8 || !current || change.isPending}>{t('Change Password')}</button>
      </div>
    </form>
  )
}
