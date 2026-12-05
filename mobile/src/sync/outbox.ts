/**
 * Offline outbox. Field operators often work where signal drops (inside chambers, rural Punjab), so writes such
 * as gate passes are queued locally with a client-generated id and sent when the network returns.
 *
 * - Every item carries `id`, sent as the Idempotency-Key header, so a retry after a lost response never creates
 *   a duplicate on the server.
 * - Items are sent oldest first; a network failure stops the flush (order is preserved).
 * - A 4xx rejection (validation, conflict such as "not enough stock") marks the item as `conflict` and keeps it
 *   for the user to review: we never silently drop or auto-merge stock movements.
 * - A 401 (session expired or revoked) stops the flush and keeps everything pending until the user signs in again.
 * - Accepted items move to a short history with the server's document number, so the phone can show the four
 *   states plainly: saved on the phone, waiting to sync, synced (with the real number), or not accepted.
 *   Nothing in the outbox is ever shown as a posted gate pass until the server has given it a number.
 */
export type OutboxStatus = 'pending' | 'conflict'

/** An entry the server accepted, kept briefly so the operator can see it went through and quote its number. */
export interface SyncedItem {
  id: string
  label: string
  createdAt: string
  syncedAt: string
  /** The server's document number, e.g. "OKR1-IN-000123". */
  serverNumber?: string
}

export interface OutboxItem {
  id: string
  method: 'POST' | 'PUT'
  path: string
  body: unknown
  createdAt: string
  attempts: number
  status: OutboxStatus
  /** Human-readable reason from the server, shown in the conflict alert. */
  error?: string
  /** Short label for lists, e.g. "Inward pass · 120 bags". */
  label: string
}

export interface KeyValueStore {
  getItem(key: string): Promise<string | null>
  setItem(key: string, value: string): Promise<void>
}

export type SendResult =
  | { ok: true; serverNumber?: string }
  | { ok: false; kind: 'network' }
  | { ok: false; kind: 'auth' }
  | { ok: false; kind: 'rejected'; message: string }

export type Sender = (item: OutboxItem) => Promise<SendResult>

const KEY = 'coldstore.outbox.v1'
const HISTORY_KEY = 'coldstore.outbox.synced.v1'
const HISTORY_LIMIT = 50

export class Outbox {
  private flushing: Promise<FlushReport> | null = null

  constructor(
    private readonly store: KeyValueStore,
    private readonly newId: () => string,
    private readonly now: () => Date = () => new Date(),
  ) {}

  async list(): Promise<OutboxItem[]> {
    const raw = await this.store.getItem(KEY)
    return raw ? (JSON.parse(raw) as OutboxItem[]) : []
  }

  /** Most recent accepted entries first. */
  async history(): Promise<SyncedItem[]> {
    const raw = await this.store.getItem(HISTORY_KEY)
    return raw ? (JSON.parse(raw) as SyncedItem[]) : []
  }

  /** Puts a rejected item back in the queue (e.g. after the stock problem was fixed on the server). Same id, so still idempotent. */
  async retry(id: string): Promise<void> {
    const items = await this.list()
    const item = items.find((i) => i.id === id)
    if (!item) return
    item.status = 'pending'
    item.error = undefined
    await this.save(items)
  }

  async enqueue(input: Pick<OutboxItem, 'method' | 'path' | 'body' | 'label'>): Promise<OutboxItem> {
    const item: OutboxItem = { ...input, id: this.newId(), createdAt: this.now().toISOString(), attempts: 0, status: 'pending' }
    await this.save([...(await this.list()), item])
    return item
  }

  async discard(id: string): Promise<void> {
    await this.save((await this.list()).filter((i) => i.id !== id))
  }

  /** Sends pending items in order. Concurrent calls share one run. */
  flush(send: Sender): Promise<FlushReport> {
    this.flushing ??= this.run(send).finally(() => {
      this.flushing = null
    })
    return this.flushing
  }

  private async run(send: Sender): Promise<FlushReport> {
    const report: FlushReport = { sent: 0, conflicts: [], stoppedOffline: false, needsSignIn: false }
    for (const item of await this.list()) {
      if (item.status !== 'pending') continue
      const result = await send(item)
      const items = await this.list()
      const current = items.find((i) => i.id === item.id)
      if (!current) continue
      current.attempts += 1

      if (result.ok) {
        report.sent += 1
        await this.save(items.filter((i) => i.id !== item.id))
        await this.remember({ id: item.id, label: item.label, createdAt: item.createdAt, syncedAt: this.now().toISOString(), serverNumber: result.serverNumber })
      } else if (result.kind === 'auth') {
        report.needsSignIn = true
        await this.save(items)
        break
      } else if (result.kind === 'rejected') {
        current.status = 'conflict'
        current.error = result.message
        report.conflicts.push({ ...current })
        await this.save(items)
      } else {
        report.stoppedOffline = true
        await this.save(items)
        break
      }
    }
    return report
  }

  private async remember(entry: SyncedItem) {
    const list = [entry, ...(await this.history()).filter((h) => h.id !== entry.id)].slice(0, HISTORY_LIMIT)
    await this.store.setItem(HISTORY_KEY, JSON.stringify(list))
  }

  private save(items: OutboxItem[]) {
    return this.store.setItem(KEY, JSON.stringify(items))
  }
}

export interface FlushReport {
  sent: number
  conflicts: OutboxItem[]
  stoppedOffline: boolean
  /** The server refused the session (expired or revoked): sign in again; nothing was lost. */
  needsSignIn: boolean
}
