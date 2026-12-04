import type { OutwardLine } from '../lib/types'
import type { OutboxItem } from './outbox'

/**
 * Bags already promised by outward passes still waiting in the outbox, per "lotId:chamberId". The phone subtracts
 * them from the (possibly cached) lot balance so an operator offline cannot queue the same bags twice.
 */
export function pendingOutward(items: OutboxItem[]): Map<string, number> {
  const out = new Map<string, number>()
  for (const item of items) {
    if (item.path !== '/api/outward-passes' || item.status !== 'pending') continue
    for (const l of (item.body as { lines?: OutwardLine[] }).lines ?? []) {
      const k = `${l.lotId}:${l.chamberId}`
      out.set(k, (out.get(k) ?? 0) + l.bags)
    }
  }
  return out
}
