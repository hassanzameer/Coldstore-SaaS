import { api, ApiError, NetworkError } from '../lib/api'
import type { OutboxItem, SendResult } from './outbox'

/**
 * Sends one outbox item. The item id is the Idempotency-Key, so a retry after a lost response is safe.
 * - Network failures, 5xx and 401 (session expired) → retry later, order preserved.
 * - Other 4xx (validation, chamber full, not found) → conflict for the user to resolve.
 */
export async function sendOutboxItem(item: OutboxItem): Promise<SendResult> {
  try {
    await api(item.path, { method: item.method, body: JSON.stringify(item.body), headers: { 'Idempotency-Key': item.id } })
    return { ok: true }
  } catch (e) {
    if (e instanceof NetworkError) return { ok: false, kind: 'network' }
    if (e instanceof ApiError && (e.status >= 500 || e.status === 401 || e.status === 429)) return { ok: false, kind: 'network' }
    return { ok: false, kind: 'rejected', message: e instanceof Error ? e.message : 'Rejected by server' }
  }
}
