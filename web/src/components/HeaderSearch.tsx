import { useQuery } from '@tanstack/react-query'
import { useCallback, useEffect, useRef, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api } from '../api/client'
import type { Customer, Paged } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { useT } from '../i18n/useT'
import { useDebounced } from '../lib/useDebounced'
import { useDismiss } from '../lib/useDismiss'
import { Icon, type IconName } from './Icon'
import { MONEY_ROLES, platformNav, tenantActions, tenantNav } from './nav'

interface Hit { key: string; to: string; label: string; hint: string; icon: IconName }

/**
 * Jump to any page or action by name, in English or Urdu, and (for people who handle money) to a customer's account.
 * Press "/" anywhere to focus it; arrows and Enter pick a result.
 */
export function HeaderSearch({ platform }: { platform: boolean }) {
  const { t } = useT()
  const { hasRole, user } = useAuth()
  const navigate = useNavigate()
  const money = !platform && hasRole(...MONEY_ROLES)
  const [q, setQ] = useState('')
  const [open, setOpen] = useState(false)
  const [cursor, setCursor] = useState(0)
  const box = useRef<HTMLDivElement>(null)
  const input = useRef<HTMLInputElement>(null)
  const close = useCallback(() => setOpen(false), [])
  useDismiss(box, open, close)

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      const el = e.target as HTMLElement
      if (e.key === '/' && !['INPUT', 'TEXTAREA', 'SELECT'].includes(el.tagName) && !el.isContentEditable) {
        e.preventDefault()
        input.current?.focus()
      }
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [])

  const term = q.trim().toLowerCase()
  const debounced = useDebounced(q.trim(), 250)
  const customers = useQuery({
    queryKey: ['customers', 'header-search', debounced],
    queryFn: () => api<Paged<Customer>>(`/api/customers?pageSize=5&search=${encodeURIComponent(debounced)}`),
    enabled: money && debounced.length >= 2,
  })

  const allowed = (roles?: string[]) => !roles || hasRole(...roles)
  const pages: Hit[] = [
    ...(platform ? platformNav : tenantNav).flatMap((g) => g.items.filter((i) => allowed(i.roles) && (!i.masterOnly || user?.isMasterAdmin)).map((i) => ({ key: i.to, to: i.to, label: t(i.label), hint: t(g.label), icon: i.icon, en: i.label }))),
    ...(platform ? [] : tenantActions.filter((i) => allowed(i.roles)).map((i) => ({ key: i.to, to: i.to, label: t(i.label), hint: t('Action'), icon: i.icon, en: i.label }))),
  ].filter((h) => term && (h.label.toLowerCase().includes(term) || h.en.toLowerCase().includes(term))).slice(0, 7)
  const people: Hit[] = money && term.length >= 2
    ? (customers.data?.items ?? []).map((c) => ({ key: c.id, to: `/customers/${c.id}/account`, label: c.name, hint: [c.code, c.village].filter(Boolean).join(' · '), icon: 'user' as const }))
    : []
  const hits = [...pages, ...people]

  function go(h: Hit) {
    setQ('')
    setOpen(false)
    input.current?.blur()
    navigate(h.to)
  }

  return (
    <div className="header-search popover-anchor" ref={box}>
      <Icon name="search" className="header-search-icon" />
      <input ref={input} type="search" value={q} role="combobox" aria-expanded={open && term.length > 0} aria-controls="header-search-results"
        aria-label={t('Search pages, actions and customers')}
        placeholder={money ? t('Search pages, actions, customers…') : t('Search pages and actions…')}
        onChange={(e) => { setQ(e.target.value); setOpen(true); setCursor(0) }}
        onFocus={() => setOpen(true)}
        onKeyDown={(e) => {
          if (e.key === 'ArrowDown') { e.preventDefault(); setCursor(Math.min(cursor + 1, hits.length - 1)) }
          else if (e.key === 'ArrowUp') { e.preventDefault(); setCursor(Math.max(cursor - 1, 0)) }
          else if (e.key === 'Enter' && hits[cursor]) { e.preventDefault(); go(hits[cursor]) }
        }} />
      <kbd className="header-search-kbd" aria-hidden>/</kbd>
      {open && term.length > 0 && (
        <ul className="popover search-results" id="header-search-results" role="listbox">
          {hits.length === 0 && <li className="muted popover-empty">{customers.isFetching ? t('Loading…') : t('No matches.')}</li>}
          {hits.map((h, i) => (
            <li key={h.key} role="option" aria-selected={i === cursor}>
              <button type="button" className={i === cursor ? 'popover-item active' : 'popover-item'} onMouseEnter={() => setCursor(i)} onClick={() => go(h)}>
                <Icon name={h.icon} />
                <span className="search-label">{h.label}</span>
                <span className="muted search-hint">{h.hint}</span>
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
