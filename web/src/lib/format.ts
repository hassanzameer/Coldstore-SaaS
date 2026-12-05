const num = new Intl.NumberFormat('en-PK')
const dateTime = new Intl.DateTimeFormat('en-PK', { dateStyle: 'medium', timeStyle: 'short', timeZone: 'Asia/Karachi' })

export const bags = (n: number) => num.format(n)
export const when = (iso: string) => dateTime.format(new Date(iso))
const money = new Intl.NumberFormat('en-PK', { maximumFractionDigits: 0 })
export const rupees = (n: number) => `Rs ${money.format(n)}`
const money2 = new Intl.NumberFormat('en-PK', { minimumFractionDigits: 0, maximumFractionDigits: 2 })
/** Exact amount (keeps paisa when present). */
export const rs = (n: number) => `${n < 0 ? '−' : ''}Rs ${money2.format(Math.abs(n))}`
const day = new Intl.DateTimeFormat('en-PK', { dateStyle: 'medium', timeZone: 'UTC' })
/** Formats a yyyy-mm-dd date without shifting it across time zones. */
export const date = (iso: string) => day.format(new Date(`${iso}T00:00:00Z`))
/** Today's date in Pakistan as yyyy-mm-dd. */
export const todayPk = () => new Date(Date.now() + 5 * 3600_000).toISOString().slice(0, 10)
export const pct = (p: number | null) => (p == null ? '—' : `${p.toFixed(1)}%`)

/** Fresh idempotency key for one submission attempt (reused on retries of the same attempt). */
export const newRequestId = () =>
  typeof crypto !== 'undefined' && 'randomUUID' in crypto ? crypto.randomUUID() : `${Date.now()}-${Math.random().toString(16).slice(2)}`

/** Shows the middle of a CNIC as stars so a slip left on a desk does not expose the whole number. */
export const maskCnic = (cnic: string | null) => {
  if (!cnic) return null
  const d = cnic.replace(/\D/g, '')
  return d.length === 13 ? `${d.slice(0, 5)}-*****${d.slice(10, 12)}-${d.slice(12)}` : cnic
}
