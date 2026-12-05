import type { PaymentMethod } from '../api/types'
import { useT } from '../i18n/useT'
import { Icon, type IconName } from './Icon'

/**
 * How money moved, with a plain icon for each. Mobile wallets use a generic phone icon, not the JazzCash or Easypaisa
 * logos, which belong to those companies.
 */
const PAYMENT_METHODS: { value: PaymentMethod; label: string; icon: IconName }[] = [
  { value: 'Cash', label: 'Cash', icon: 'cash' },
  { value: 'BankTransfer', label: 'Bank transfer', icon: 'bank' },
  { value: 'Cheque', label: 'Cheque', icon: 'cheque' },
  { value: 'JazzCash', label: 'JazzCash', icon: 'phone' },
  { value: 'Easypaisa', label: 'Easypaisa', icon: 'phone' },
]

const byValue = Object.fromEntries(PAYMENT_METHODS.map((m) => [m.value, m])) as Record<PaymentMethod, (typeof PAYMENT_METHODS)[number]>

/** Pick a method from tiles with icons. A radio group, so arrow keys and screen readers work as with any radio buttons. */
export function PaymentMethodPicker({ value, onChange, label = 'Method', order, translate = true, className }: {
  value: PaymentMethod; onChange: (m: PaymentMethod) => void; label?: string; order?: PaymentMethod[]; translate?: boolean; className?: string
}) {
  const { t } = useT()
  const tr = (s: string) => (translate ? t(s) : s)
  const options = (order ?? PAYMENT_METHODS.map((m) => m.value)).map((v) => byValue[v])
  return (
    <fieldset className={`method-picker ${className ?? 'span-all'}`}>
      <legend>{tr(label)}</legend>
      <div className="method-options">
        {options.map((m) => (
          <label key={m.value} className={value === m.value ? 'method-option selected' : 'method-option'}>
            <input type="radio" name={`method-${label}`} value={m.value} checked={value === m.value} onChange={() => onChange(m.value)} />
            <span className="method-icon"><Icon name={m.icon} /></span>
            <span className="method-label">{tr(m.label)}</span>
            <Icon name="check" className="method-check" />
          </label>
        ))}
      </div>
    </fieldset>
  )
}

/** A method shown in a table or summary: icon and name. */
export function PaymentMethodBadge({ method, translate = true }: { method: PaymentMethod; translate?: boolean }) {
  const { t } = useT()
  const m = byValue[method]
  if (!m) return <>{method}</>
  return <span className="method-badge"><Icon name={m.icon} />{translate ? t(m.label) : m.label}</span>
}
