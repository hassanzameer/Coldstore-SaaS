import { useCallback, useId, useRef, useState, type KeyboardEvent } from 'react'
import type { PaymentMethod } from '../api/types'
import { useT } from '../i18n/useT'
import { useDismiss } from '../lib/useDismiss'
import { Icon, type IconName } from './Icon'

/**
 * How money moved, each with an icon. The app first tries the store's own icon file in web/public/payment-icons/
 * (for example jazzcash.svg); until that file exists it shows the generic line icon named here. Mobile wallets use a
 * generic phone icon by default, never the JazzCash or Easypaisa logos, which belong to those companies.
 */
const PAYMENT_METHODS: { value: PaymentMethod; label: string; icon: IconName; file: string }[] = [
  { value: 'Cash', label: 'Cash', icon: 'cash', file: 'cash' },
  { value: 'BankTransfer', label: 'Bank transfer', icon: 'bank', file: 'bank-transfer' },
  { value: 'Cheque', label: 'Cheque', icon: 'cheque', file: 'cheque' },
  { value: 'JazzCash', label: 'JazzCash', icon: 'phone', file: 'jazzcash' },
  { value: 'Easypaisa', label: 'Easypaisa', icon: 'phone', file: 'easypaisa' },
]

const byValue = Object.fromEntries(PAYMENT_METHODS.map((m) => [m.value, m])) as Record<PaymentMethod, (typeof PAYMENT_METHODS)[number]>

/** Icon files that failed to load, so each is only tried once per visit. */
const missing = new Set<string>()

function MethodIcon({ method }: { method: PaymentMethod }) {
  const m = byValue[method]
  const [failed, setFailed] = useState(() => missing.has(m.file))
  if (failed) return <span className="method-icon"><Icon name={m.icon} /></span>
  return (
    <span className="method-icon">
      <img src={`/payment-icons/${m.file}.svg`} alt="" width={20} height={20} onError={() => { missing.add(m.file); setFailed(true) }} />
    </span>
  )
}

/**
 * A dropdown of payment methods that shows each method's icon, which a native select cannot. It behaves like a select:
 * Enter, Space or Alt+Down opens it, arrows, Home and End move, typing a letter jumps, Enter picks and Escape closes.
 */
export function PaymentMethodSelect({ value, onChange, label = 'Method', order, translate = true }: {
  value: PaymentMethod; onChange: (m: PaymentMethod) => void; label?: string; order?: PaymentMethod[]; translate?: boolean
}) {
  const { t } = useT()
  const tr = (s: string) => (translate ? t(s) : s)
  const options = (order ?? PAYMENT_METHODS.map((m) => m.value)).map((v) => byValue[v])
  const [open, setOpen] = useState(false)
  const [active, setActive] = useState(0)
  const box = useRef<HTMLDivElement>(null)
  const button = useRef<HTMLButtonElement>(null)
  const id = useId()
  const close = useCallback(() => setOpen(false), [setOpen])
  useDismiss(box, open, close)

  const current = Math.max(0, options.findIndex((o) => o.value === value))
  function show() { setActive(current); setOpen(true) }
  function pick(i: number) { onChange(options[i].value); setOpen(false); button.current?.focus() }

  function onKey(e: KeyboardEvent) {
    const last = options.length - 1
    if (!open) {
      if (['ArrowDown', 'ArrowUp', 'Enter', ' '].includes(e.key)) { e.preventDefault(); show() }
      return
    }
    if (e.key === 'ArrowDown') { e.preventDefault(); setActive(Math.min(active + 1, last)) }
    else if (e.key === 'ArrowUp') { e.preventDefault(); setActive(Math.max(active - 1, 0)) }
    else if (e.key === 'Home') { e.preventDefault(); setActive(0) }
    else if (e.key === 'End') { e.preventDefault(); setActive(last) }
    else if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); pick(active) }
    else if (e.key === 'Escape' || e.key === 'Tab') { setOpen(false) }
    else if (e.key.length === 1) {
      const k = e.key.toLowerCase()
      const from = options.findIndex((o, i) => i > active && tr(o.label).toLowerCase().startsWith(k))
      const hit = from >= 0 ? from : options.findIndex((o) => tr(o.label).toLowerCase().startsWith(k))
      if (hit >= 0) setActive(hit)
    }
  }

  const selected = byValue[value]
  return (
    <div className="field method-select popover-anchor" ref={box}>
      <span className="field-label" id={`${id}-label`}>{tr(label)}</span>
      <button ref={button} type="button" className="select-button" aria-haspopup="listbox" aria-expanded={open}
        aria-labelledby={`${id}-label ${id}-value`} aria-controls={`${id}-list`}
        aria-activedescendant={open ? `${id}-opt-${active}` : undefined}
        onClick={() => (open ? setOpen(false) : show())} onKeyDown={onKey}>
        <MethodIcon method={value} />
        <span id={`${id}-value`} className="select-value">{tr(selected.label)}</span>
        <Icon name="chevronDown" className="select-chevron" />
      </button>
      {open && (
        <ul className="popover select-list" role="listbox" id={`${id}-list`} aria-labelledby={`${id}-label`}>
          {options.map((o, i) => (
            <li key={o.value} id={`${id}-opt-${i}`} role="option" aria-selected={o.value === value}
              className={i === active ? 'select-option active' : 'select-option'}
              onMouseEnter={() => setActive(i)} onMouseDown={(e) => e.preventDefault()} onClick={() => pick(i)}>
              <MethodIcon method={o.value} />
              <span className="select-value">{tr(o.label)}</span>
              {o.value === value && <Icon name="check" className="select-check" />}
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}

/** A method shown in a table or summary: icon and name. */
export function PaymentMethodBadge({ method, translate = true }: { method: PaymentMethod; translate?: boolean }) {
  const { t } = useT()
  const m = byValue[method]
  if (!m) return <>{method}</>
  return <span className="method-badge"><MethodIcon method={method} />{translate ? t(m.label) : m.label}</span>
}
