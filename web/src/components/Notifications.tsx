import { useQuery } from '@tanstack/react-query'
import { useCallback, useRef, useState } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api/client'
import type { FacilityOccupancy, Reminder } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { useT } from '../i18n/useT'
import { pct, rs } from '../lib/format'
import { useDismiss } from '../lib/useDismiss'
import { Icon } from './Icon'
import { MONEY_ROLES } from './nav'

interface Note { key: string; to: string; tone: 'bad' | 'warn'; title: string; detail: string }

/**
 * Things that need someone today, from data the store already has: payments due today or overdue (for people who handle
 * money) and cold stores or chambers that are nearly or completely full.
 */
export function Notifications() {
  const { t } = useT()
  const { hasRole } = useAuth()
  const money = hasRole(...MONEY_ROLES)
  const [open, setOpen] = useState(false)
  const ref = useRef<HTMLDivElement>(null)
  const close = useCallback(() => setOpen(false), [])
  useDismiss(ref, open, close)

  const due = useQuery({ queryKey: ['reminders', 'all', 0], queryFn: () => api<Reminder[]>('/api/reminders?dueWithinDays=0'), enabled: money })
  const occupancy = useQuery({ queryKey: ['occupancy'], queryFn: () => api<FacilityOccupancy[]>('/api/occupancy') })

  const notes: Note[] = []
  const reminders = Array.isArray(due.data) ? due.data : []
  const overdue = reminders.filter((r) => r.daysOverdue > 0)
  if (overdue.length)
    notes.push({ key: 'overdue', to: '/accounts', tone: 'bad', title: t('{n} overdue payments', { n: overdue.length }),
      detail: t('{amount} owed by these customers', { amount: rs(overdue.reduce((s, r) => s + r.balance, 0)) }) })
  const today = reminders.length - overdue.length
  if (today)
    notes.push({ key: 'today', to: '/accounts', tone: 'warn', title: t('{n} payments due today', { n: today }), detail: t('See accounts') })
  for (const f of Array.isArray(occupancy.data) ? occupancy.data : []) {
    const full = f.chambers.filter((c) => c.capacityBags > 0 && c.freeBags <= 0)
    if (f.percent != null && f.percent >= 90)
      notes.push({ key: `f-${f.facilityId}`, to: `/inventory?facility=${f.facilityId}`, tone: f.percent >= 100 ? 'bad' : 'warn',
        title: t('{name} is {p} full', { name: f.name, p: pct(f.percent) }), detail: t('{n} bags free', { n: Math.max(0, f.capacityBags - f.occupiedBags).toLocaleString('en-PK') }) })
    else if (full.length)
      notes.push({ key: `c-${f.facilityId}`, to: `/inventory?facility=${f.facilityId}`, tone: 'warn',
        title: t('{n} full chambers in {name}', { n: full.length, name: f.name }), detail: full.map((c) => c.code).join(', ') })
  }

  return (
    <div className="popover-anchor" ref={ref}>
      <button type="button" className="icon-button" aria-label={notes.length ? t('Notifications ({n})', { n: notes.length }) : t('Notifications')}
        aria-expanded={open} onClick={() => setOpen(!open)}>
        <Icon name="bell" />
        {notes.length > 0 && <span className="dot" aria-hidden>{notes.length}</span>}
      </button>
      {open && (
        <div className="popover notes-popover" role="dialog" aria-label={t('Notifications')}>
          <div className="popover-head"><strong>{t('Notifications')}</strong></div>
          {notes.length === 0 ? <p className="muted popover-empty">{t('Nothing needs attention right now.')}</p> : (
            <ul className="notes">
              {notes.map((n) => (
                <li key={n.key}>
                  <Link to={n.to} onClick={close} className="note">
                    <span className={`note-icon ${n.tone}`}><Icon name={n.key.startsWith('f-') || n.key.startsWith('c-') ? 'gauge' : 'clock'} /></span>
                    <span><strong>{n.title}</strong><span className="muted">{n.detail}</span></span>
                  </Link>
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
    </div>
  )
}
