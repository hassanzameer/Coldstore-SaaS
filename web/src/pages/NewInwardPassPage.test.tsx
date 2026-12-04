import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { NewInwardPassPage } from './NewInwardPassPage'

const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status, headers: { 'content-type': 'application/json' } })

const occupancy = [{
  facilityId: 'f1', name: 'Okara Plant 1', code: 'OKR1', capacityBags: 2000, occupiedBags: 1500, percent: 75,
  chambers: [{ chamberId: 'c1', facilityId: 'f1', code: 'C1', name: 'Chamber 1', capacityBags: 2000, occupiedBags: 1500, freeBags: 500, percent: 75 }],
}]
const customer = { id: 'cu1', code: 'C-0001', name: 'Muhammad Aslam', fatherName: 'Ghulam Rasool', village: 'Chak 12', nameUr: null, cnic: null, phone: null, city: null, type: 'Farmer', isActive: true }

function setup(postResponses: Response[]) {
  const posts: RequestInit[] = []
  vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
    const url = String(input)
    if (url.endsWith('/api/occupancy')) return json(occupancy)
    if (url.endsWith('/api/commodities')) return json([{ id: 'p1', name: 'Potato', variety: 'Seed', nameUr: null, defaultBagWeightKg: 110, isActive: true }])
    if (url.includes('/api/customers')) return json({ items: [customer], page: 1, pageSize: 8, total: 1 })
    if (url.endsWith('/api/inward-passes') && init?.method === 'POST') {
      posts.push(init)
      return postResponses.shift()!
    }
    return json({}, 404)
  })
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MemoryRouter><NewInwardPassPage /></MemoryRouter>
    </QueryClientProvider>,
  )
  return posts
}

async function fillForm(bags: string) {
  const user = userEvent.setup()
  await screen.findByRole('option', { name: 'Okara Plant 1' })
  await user.type(screen.getByPlaceholderText('Type name, code, phone or CNIC'), 'aslam')
  await user.click(await screen.findByRole('option', { name: /Muhammad Aslam/ }))
  await user.selectOptions(screen.getByLabelText('Chamber 1'), 'c1')
  await user.type(screen.getByLabelText('Bags 1'), bags)
  return user
}

describe('new inward pass', () => {
  afterEach(() => vi.restoreAllMocks())

  it('warns when bags exceed free space in the chamber', async () => {
    setup([])
    await fillForm('600')
    expect(screen.getByText('Only 500 free')).toBeInTheDocument()
  })

  it('reuses the idempotency key when retrying a failed post, then shows the pass number', async () => {
    const posts = setup([
      json({ title: 'Service unavailable' }, 503),
      json({ id: 'p1', number: 'OKR1-IN-000042', totalBags: 120, commodityName: 'Potato (Seed)', customerName: 'Muhammad Aslam', lines: [] }, 201),
    ])
    const user = await fillForm('120')
    await user.click(screen.getByRole('button', { name: 'Post pass (120 bags)' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('Service unavailable')

    await user.click(screen.getByRole('button', { name: 'Post pass (120 bags)' }))
    expect(await screen.findByRole('status')).toHaveTextContent('Pass OKR1-IN-000042 posted.')

    await waitFor(() => expect(posts).toHaveLength(2))
    const keys = posts.map((p) => new Headers(p.headers).get('Idempotency-Key'))
    expect(keys[0]).toBeTruthy()
    expect(keys[1]).toBe(keys[0])
    expect(JSON.parse(String(posts[0].body))).toMatchObject({ facilityId: 'f1', customerId: 'cu1', commodityId: 'p1', lines: [{ chamberId: 'c1', bags: 120 }] })
  })
})
