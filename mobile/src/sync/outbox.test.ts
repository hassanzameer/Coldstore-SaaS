import { describe, expect, it } from '@jest/globals'
import { Outbox, type KeyValueStore, type SendResult } from './outbox'

function memoryStore(): KeyValueStore {
  const data = new Map<string, string>()
  return {
    getItem: async (k) => data.get(k) ?? null,
    setItem: async (k, v) => {
      data.set(k, v)
    },
  }
}

function makeOutbox() {
  let n = 0
  return new Outbox(memoryStore(), () => `id-${++n}`, () => new Date('2026-12-04T10:00:00Z'))
}

const pass = (label: string) => ({ method: 'POST' as const, path: '/api/inward-passes', body: { label }, label })

describe('Outbox', () => {
  it('queues items with stable ids and sends them in order', async () => {
    const outbox = makeOutbox()
    await outbox.enqueue(pass('first'))
    await outbox.enqueue(pass('second'))

    const sent: string[] = []
    const report = await outbox.flush(async (item) => {
      sent.push(item.id)
      return { ok: true }
    })

    expect(sent).toEqual(['id-1', 'id-2'])
    expect(report).toEqual({ sent: 2, conflicts: [], stoppedOffline: false, needsSignIn: false })
    expect(await outbox.list()).toEqual([])
  })

  it('stops at the first network failure and keeps the rest for later, in order', async () => {
    const outbox = makeOutbox()
    await outbox.enqueue(pass('a'))
    await outbox.enqueue(pass('b'))
    await outbox.enqueue(pass('c'))

    const results: SendResult[] = [{ ok: true }, { ok: false, kind: 'network' }]
    const report = await outbox.flush(async () => results.shift() ?? { ok: true })

    expect(report.sent).toBe(1)
    expect(report.stoppedOffline).toBe(true)
    const left = await outbox.list()
    expect(left.map((i) => i.id)).toEqual(['id-2', 'id-3'])
    expect(left[0].attempts).toBe(1)
    expect(left[1].attempts).toBe(0)
  })

  it('marks server rejections as conflicts for the user instead of dropping them', async () => {
    const outbox = makeOutbox()
    await outbox.enqueue(pass('too many bags'))
    await outbox.enqueue(pass('fine'))

    const report = await outbox.flush(async (item) =>
      item.id === 'id-1' ? { ok: false, kind: 'rejected', message: 'Only 80 bags left in lot L-12' } : { ok: true },
    )

    expect(report.sent).toBe(1)
    expect(report.conflicts).toHaveLength(1)
    expect(report.conflicts[0].error).toBe('Only 80 bags left in lot L-12')
    const left = await outbox.list()
    expect(left).toHaveLength(1)
    expect(left[0].status).toBe('conflict')

    // Conflicts are not retried automatically.
    const again = await outbox.flush(async () => ({ ok: true }))
    expect(again.sent).toBe(0)
    await outbox.discard('id-1')
    expect(await outbox.list()).toEqual([])
  })

  it('shares one flush between concurrent callers', async () => {
    const outbox = makeOutbox()
    await outbox.enqueue(pass('only once'))
    let calls = 0
    const send = async () => {
      calls += 1
      return { ok: true } as const
    }
    await Promise.all([outbox.flush(send), outbox.flush(send)])
    expect(calls).toBe(1)
  })

  it('keeps accepted entries in a short history with the server number', async () => {
    const outbox = makeOutbox()
    await outbox.enqueue(pass('Inward · Aslam · 120 bags'))
    await outbox.flush(async () => ({ ok: true, serverNumber: 'OKR1-IN-000123' }))
    const history = await outbox.history()
    expect(history).toHaveLength(1)
    expect(history[0]).toMatchObject({ id: 'id-1', label: 'Inward · Aslam · 120 bags', serverNumber: 'OKR1-IN-000123' })
    expect(await outbox.list()).toEqual([])
  })

  it('stops on an expired session and keeps everything queued for after sign-in', async () => {
    const outbox = makeOutbox()
    await outbox.enqueue(pass('a'))
    await outbox.enqueue(pass('b'))
    const report = await outbox.flush(async () => ({ ok: false, kind: 'auth' }))
    expect(report.needsSignIn).toBe(true)
    expect(report.sent).toBe(0)
    const left = await outbox.list()
    expect(left.map((i) => i.status)).toEqual(['pending', 'pending'])

    // After signing in again the same ids are sent, so the server cannot post them twice.
    const sent: string[] = []
    await outbox.flush(async (item) => { sent.push(item.id); return { ok: true } })
    expect(sent).toEqual(['id-1', 'id-2'])
  })

  it('can send a rejected entry again with the same idempotency key', async () => {
    const outbox = makeOutbox()
    await outbox.enqueue(pass('blocked by dues'))
    await outbox.flush(async () => ({ ok: false, kind: 'rejected', message: 'Customer owes Rs 5,000' }))
    await outbox.retry('id-1')
    const [item] = await outbox.list()
    expect(item.status).toBe('pending')
    expect(item.error).toBeUndefined()
    const ids: string[] = []
    await outbox.flush(async (i) => { ids.push(i.id); return { ok: true } })
    expect(ids).toEqual(['id-1'])
  })

  it('history keeps only the most recent entries', async () => {
    const outbox = makeOutbox()
    for (let i = 0; i < 55; i++) await outbox.enqueue(pass(`p${i}`))
    await outbox.flush(async () => ({ ok: true }))
    const history = await outbox.history()
    expect(history).toHaveLength(50)
    expect(history[0].label).toBe('p54')
  })
})
