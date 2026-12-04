import { describe, expect, it } from '@jest/globals'
import type { OutboxItem } from './outbox'
import { pendingOutward } from './pendingOutward'

const item = (path: string, lines: unknown[], status: OutboxItem['status'] = 'pending'): OutboxItem => ({
  id: Math.random().toString(), method: 'POST', path, body: { lines }, createdAt: '', attempts: 0, status, label: '',
})

describe('pendingOutward', () => {
  it('sums queued outward bags per lot and chamber, ignoring inward and rejected items', () => {
    const totals = pendingOutward([
      item('/api/outward-passes', [{ lotId: 'l1', chamberId: 'c1', bags: 30 }, { lotId: 'l1', chamberId: 'c2', bags: 5 }]),
      item('/api/outward-passes', [{ lotId: 'l1', chamberId: 'c1', bags: 20 }]),
      item('/api/outward-passes', [{ lotId: 'l1', chamberId: 'c1', bags: 999 }], 'conflict'),
      item('/api/inward-passes', [{ chamberId: 'c1', bags: 100 }]),
    ])
    expect(totals.get('l1:c1')).toBe(50)
    expect(totals.get('l1:c2')).toBe(5)
    expect(totals.size).toBe(2)
  })
})
