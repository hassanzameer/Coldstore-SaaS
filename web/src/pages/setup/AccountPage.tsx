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
  function submit(e: FormEvent) {
    e.preventDefault()
    change.mutate()
  }
  return (
    <form className="card form-grid" onSubmit={submit} aria-label={t('Change my password')}>
      <h2 className="span-all">{t('Change my password')}</h2>
      <label>{t('Current password')}<input required type="password" autoComplete="current-password" value={current} onChange={(e) => setCurrent(e.target.value)} /></label>
      <label>{t('New password')}<input required minLength={8} type="password" autoComplete="new-password" value={next} onChange={(e) => setNext(e.target.value)} /></label>
      <label>{t('New password again')}<input required type="password" autoComplete="new-password" value={repeat} onChange={(e) => setRepeat(e.target.value)} />
        {mismatch && <span className="error">{t('The two new passwords differ.')}</span>}
      </label>
      <div className="actions span-all">
        <button type="submit" className="primary" disabled={mismatch || next.length < 8 || change.isPending}>{t('Change password')}</button>
        {change.isError && <span role="alert" className="error">{change.error.message}</span>}
        {change.isSuccess && <span className="success">{t('Password changed.')}</span>}
      </div>
    </form>
  )
}
