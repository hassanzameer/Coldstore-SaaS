const num = new Intl.NumberFormat('en-PK')
const dateTime = new Intl.DateTimeFormat('en-PK', { dateStyle: 'medium', timeStyle: 'short', timeZone: 'Asia/Karachi' })

export const bags = (n: number) => num.format(n)
export const when = (iso: string) => dateTime.format(new Date(iso))
const money = new Intl.NumberFormat('en-PK', { maximumFractionDigits: 0 })
export const rupees = (n: number) => `Rs ${money.format(n)}`
export const pct = (p: number | null) => (p == null ? '—' : `${p.toFixed(1)}%`)

/** Fresh idempotency key for one submission attempt (reused on retries of the same attempt). */
export const newRequestId = () =>
  typeof crypto !== 'undefined' && 'randomUUID' in crypto ? crypto.randomUUID() : `${Date.now()}-${Math.random().toString(16).slice(2)}`
