import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { NewOutwardPassPage } from './NewOutwardPassPage'

const roles = { current: ['Owner'] }
vi.mock('../auth/useAuth', () => ({
  useAuth: () => ({ hasRole: (...r: string[]) => r.some((x) => roles.current.includes(x)) }),
}))

const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status, headers: { 'content-type': 'application/json' } })

const occupancy = [{ facilityId: 'f1', name: 'Okara Plant 1', code: 'OKR1', capacityBags: 2000, occupiedBags: 500, percent: 25, chambers: [] }]
const customer = { id: 'cu1', code: 'C-0001', name: 'Muhammad Aslam', fatherName: null, village: null, nameUr: null, cnic: null, phone: null, city: null, type: 'Farmer', isActive: true }
const lot = {
  id: 'l1', number: 'OKR1-IN-000001', receivedAt: '2026-03-01T05:00:00Z', facilityId: 'f1', facilityCode: 'OKR1', customerId: 'cu1',
  customerName: 'Muhammad Aslam', customerCode: 'C-0001', commodityName: 'Potato (Seed)', seasonName: '2026', bagMark: 'MA',
  bagsReceived: 500, bagsOnHand: 500, bagsReserved: 100,
  chambers: [{ chamberId: 'c1', chamberCode: 'C1', bags: 500, reserved: 100 }],
}

function setup(outstanding: number, rentPerBag = 0) {
  const posts: RequestInit[] = []
  vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
    const url = String(input)
    if (url.endsWith('/api/occupancy')) return json(occupancy)
    if (url.endsWith('/rent-quote')) {
      const bagsOut = (JSON.parse(String(init!.body)).lines as { bags: number }[]).reduce((s, l) => s + l.bags, 0)
      const rent = bagsOut * rentPerBag
      return json({ balance: outstanding, earlierSeasonRent: 0, seasonRentOnTheseBags: rent, toCollect: Math.max(outstanding + rent, 0) })
    }
    if (url.includes('/api/customers')) return json({ items: [customer], page: 1, pageSize: 8, total: 1 })
    if (url.includes('/api/lots')) return json({ items: [lot], page: 1, pageSize: 200, total: 1 })
    if (url.includes('/api/reservations')) return json({ items: [], page: 1, pageSize: 50, total: 0 })
    if (url.endsWith('/api/outward-passes') && init?.method === 'POST') {
      posts.push(init)
      return json({ id: 'p1', number: 'OKR1-OUT-000001', totalBags: 50, customerName: 'Muhammad Aslam', lines: [] }, 201)
    }
    return json({}, 404)
  })
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MemoryRouter><NewOutwardPassPage /></MemoryRouter>
    </QueryClientProvider>,
  )
  return posts
}

async function pickCustomer() {
  const user = userEvent.setup()
  await screen.findByRole('option', { name: 'Okara Plant 1' })
  await user.type(screen.getByPlaceholderText('Type name, code, phone or CNIC'), 'aslam')
  await user.click(await screen.findByRole('option', { name: /Muhammad Aslam/ }))
  return user
}

describe('new outward pass', () => {
  afterEach(() => { vi.restoreAllMocks(); roles.current = ['Owner'] })

  it('limits bags to the unreserved stock and fills "All" with it', async () => {
    setup(0)
    const user = await pickCustomer()
    const input = await screen.findByLabelText('Bags out OKR1-IN-000001 C1')
    await user.type(input, '401')
    expect(screen.getByText('Only 400 can go out')).toBeTruthy()
    expect(screen.getByRole('button', { name: /Post pass/ })).toHaveProperty('disabled', true)

    await user.click(screen.getByRole('button', { name: 'All' }))
    expect(input).toHaveProperty('value', '400')
    expect(screen.getByRole('button', { name: 'Post pass (400 bags)' })).toHaveProperty('disabled', false)
  })

  it('posts the chosen lines with an idempotency key', async () => {
    const posts = setup(0)
    const user = await pickCustomer()
    await user.type(await screen.findByLabelText('Bags out OKR1-IN-000001 C1'), '50')
    await user.click(screen.getByRole('button', { name: 'Post pass (50 bags)' }))
    await screen.findByText(/Pass OKR1-OUT-000001 posted/)
    const body = JSON.parse(String(posts[0].body))
    expect(body.lines).toEqual([{ lotId: 'l1', chamberId: 'c1', bags: 50 }])
    expect(body.overrideDues).toBe(false)
    expect(new Headers(posts[0].headers).get('Idempotency-Key')).toBeTruthy()
  })

  it('blocks on unpaid dues and lets an owner override with a reason', async () => {
    const posts = setup(12500)
    const user = await pickCustomer()
    await screen.findByText(/Collect Rs 12,500 from Muhammad Aslam/)
    await user.type(await screen.findByLabelText('Bags out OKR1-IN-000001 C1'), '10')
    const submit = screen.getByRole('button', { name: 'Post pass (10 bags)' })
    expect(submit).toHaveProperty('disabled', true)

    await user.click(screen.getByLabelText(/Release anyway/))
    await user.type(screen.getByLabelText('Reason for override'), 'Will pay after sale')
    expect(submit).toHaveProperty('disabled', false)
    await user.click(submit)
    await waitFor(() => expect(posts).toHaveLength(1))
    expect(JSON.parse(String(posts[0].body))).toMatchObject({ overrideDues: true, overrideReason: 'Will pay after sale' })
  })

  it('asks for the season rent on the bags going out even when the account is clear', async () => {
    const posts = setup(0, 300)
    const user = await pickCustomer()
    await user.type(await screen.findByLabelText('Bags out OKR1-IN-000001 C1'), '10')
    expect(await screen.findByText(/Collect Rs 3,000 from Muhammad Aslam/)).toBeTruthy()
    expect(screen.getByText('Season rent on these bags')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Post pass (10 bags)' })).toHaveProperty('disabled', true)
    expect(posts).toHaveLength(0)
  })

  it('shows rent already covered by an advance payment without blocking', async () => {
    setup(-5000, 300)
    const user = await pickCustomer()
    await user.type(await screen.findByLabelText('Bags out OKR1-IN-000001 C1'), '10')
    expect(await screen.findByText(/covered by payments already made/)).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Post pass (10 bags)' })).toHaveProperty('disabled', false)
  })

  it('does not offer the override to an operator', async () => {
    roles.current = ['Operator']
    setup(12500)
    await pickCustomer()
    await screen.findByText(/ask an Owner or Admin/)
    expect(screen.queryByLabelText(/Release anyway/)).toBeNull()
  })
})
