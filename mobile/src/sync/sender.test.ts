import { afterEach, describe, expect, it, jest } from '@jest/globals'
import type { OutboxItem } from './outbox'

jest.mock('../lib/config', () => ({ apiBaseUrl: () => 'http://api.test' }))
import { sendOutboxItem } from './sender'

const item: OutboxItem = {
  id: 'key-123', method: 'POST', path: '/api/inward-passes', body: { bags: 10 }, createdAt: '', attempts: 0, status: 'pending', label: 'Inward',
}

const respond = (status: number, body: unknown = {}) =>
  jest.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(JSON.stringify(body), { status, headers: { 'content-type': 'application/json' } }))

describe('sendOutboxItem', () => {
  afterEach(() => {
    jest.restoreAllMocks()
  })

  it('sends the item id as the idempotency key', async () => {
    const fetchMock = respond(201, { id: 'x', number: 'PL1-IN-000007' })
    expect(await sendOutboxItem(item)).toEqual({ ok: true, serverNumber: 'PL1-IN-000007' })
    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit]
    expect(url).toBe('http://api.test/api/inward-passes')
    expect((init.headers as Record<string, string>)['Idempotency-Key']).toBe('key-123')
  })

  it('asks for a new sign-in on 401 and keeps the item', async () => {
    respond(401, { title: 'Your session has ended.', code: 'session_revoked' })
    expect(await sendOutboxItem(item)).toEqual({ ok: false, kind: 'auth' })
  })

  it.each([500, 503, 429])('treats %i as temporary and keeps the item', async (status) => {
    respond(status)
    expect(await sendOutboxItem(item)).toEqual({ ok: false, kind: 'network' })
  })

  it('treats a dropped connection as temporary', async () => {
    jest.spyOn(globalThis, 'fetch').mockRejectedValue(new TypeError('Network request failed'))
    expect(await sendOutboxItem(item)).toEqual({ ok: false, kind: 'network' })
  })

  it('surfaces business rejections as conflicts with the server message', async () => {
    respond(422, { title: 'Chamber C1 has space for 20 more bags, but 50 were entered.', code: 'chamber_full' })
    expect(await sendOutboxItem(item)).toEqual({ ok: false, kind: 'rejected', message: 'Chamber C1 has space for 20 more bags, but 50 were entered.' })
  })
})
