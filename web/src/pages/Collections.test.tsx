import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { CollectionsPage } from './CollectionsPage'
import { NewTruckLoadPage } from './NewTruckLoadPage'

vi.mock('../auth/useAuth', () => ({ useAuth: () => ({ hasRole: () => true }) }))

const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status, headers: { 'content-type': 'application/json' } })
const person = (id: string, name: string) => ({ id, code: `C-${id}`, name, fatherName: null, village: null, nameUr: null, cnic: null, phone: null, city: null, type: 'Farmer', isActive: true })
const people = [person('a', 'Muhammad Aslam'), person('b', 'Haji Nawaz')]
const lotFor = (id: string, bags: number) => ({
  id: `lot-${id}`, number: `PL1-IN-00000${id}`, receivedAt: '2026-03-01T05:00:00Z', facilityId: 'f1', facilityCode: 'PL1', customerId: id,
  customerName: '', customerCode: '', commodityName: 'Potato', seasonName: '2026', bagMark: null, bagsReceived: bags, bagsOnHand: bags, bagsReserved: 0,
  chambers: [{ chamberId: 'c1', chamberCode: 'C1', bags, reserved: 0 }],
})

function mount(page: React.ReactNode) {
  const posts: { url: string; init: RequestInit }[] = []
  vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
    const url = String(input)
    if (url.endsWith('/rent-quote')) return json({ balance: 0, earlierSeasonRent: 0, seasonRentOnTheseBags: 0, toCollect: 0 })
    if (init?.method === 'POST') {
      posts.push({ url, init })
      if (url.endsWith('/api/collections')) return json({ id: 'x', number: 'COL-000001', creditedToAccounts: 40000, paidOut: 60000 }, 201)
      return json({ id: 't', number: 'PL1-TRK-000001', totalBags: 70, customers: 2, passes: [] }, 201)
    }
    if (url.includes('/api/collections')) return json({ items: [], page: 1, pageSize: 50, total: 0 })
    if (url.endsWith('/api/occupancy')) return json([{ facilityId: 'f1', name: 'Plant', code: 'PL1', capacityBags: 1000, occupiedBags: 0, percent: 0, chambers: [] }])
    if (url.includes('/dues')) return json({ customerId: '', outstanding: 0, blocksOutward: false })
    if (url.includes('/api/customers')) {
      const q = new URL(url, 'http://x').searchParams.get('search') ?? ''
      return json({ items: people.filter((p) => p.name.toLowerCase().includes(q.toLowerCase())), page: 1, pageSize: 8, total: 1 })
    }
    if (url.includes('/api/lots')) {
      const id = new URL(url, 'http://x').searchParams.get('customerId')!
      return json({ items: [lotFor(id, id === 'a' ? 100 : 50)], page: 1, pageSize: 200, total: 1 })
    }
    return json({}, 404)
  })
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MemoryRouter>{page}</MemoryRouter>
    </QueryClientProvider>,
  )
  return posts
}

async function pick(user: ReturnType<typeof userEvent.setup>, scope: HTMLElement, name: string) {
  const inputs = within(scope).getAllByPlaceholderText('Type name, code, phone or CNIC')
  await user.type(inputs[inputs.length - 1], name.split(' ')[1])
  await user.click(await within(scope).findByRole('option', { name: new RegExp(name) }))
}

describe('cheque split', () => {
  afterEach(() => vi.restoreAllMocks())

  it('only records when the shares add up, and sends each handling', async () => {
    const posts = mount(<CollectionsPage />)
    const user = userEvent.setup()
    const form = screen.getByRole('form', { name: 'Record a cheque' })
    await user.type(within(form).getByLabelText('Received from'), 'Malik Traders')
    await user.type(within(form).getByLabelText('Amount (Rs)'), '100000')
    await pick(user, form, 'Muhammad Aslam')
    await user.type(within(form).getByLabelText('Share 1'), '40000')
    expect(within(form).getByText('Rs 60,000 left to split')).toBeTruthy()
    expect(within(form).getByRole('button', { name: /Record Rs/ })).toHaveProperty('disabled', true)

    await user.click(within(form).getByRole('button', { name: 'Add a party' }))
    expect(within(form).getByLabelText('Share 2')).toHaveProperty('value', '60000')
    await pick(user, form, 'Haji Nawaz')
    await user.selectOptions(within(form).getByLabelText('Handling 2'), 'PaidOut')
    expect(within(form).getByText('Fully split')).toBeTruthy()

    await user.click(within(form).getByRole('button', { name: 'Record Rs 100,000' }))
    await screen.findByText(/COL-000001 recorded/)
    const body = JSON.parse(String(posts[0].init.body))
    expect(body.shares).toEqual([
      { customerId: 'a', amount: 40000, handling: 'CreditToAccount', paidOutHow: null },
      { customerId: 'b', amount: 60000, handling: 'PaidOut', paidOutHow: null },
    ])
    expect(new Headers(posts[0].init.headers).get('Idempotency-Key')).toBeTruthy()
  })
})

describe('truck with several customers', () => {
  afterEach(() => vi.restoreAllMocks())

  it('posts one part per customer on one truck', async () => {
    const posts = mount(<NewTruckLoadPage />)
    const user = userEvent.setup()
    await screen.findByRole('option', { name: 'Plant' })
    await user.type(screen.getByLabelText('Vehicle number'), 'LHR-4455')

    const first = screen.getByRole('group', { name: 'Customer 1' })
    await pick(user, first, 'Muhammad Aslam')
    await user.type(await within(first).findByLabelText('Bags out PL1-IN-00000a C1'), '20')

    await user.click(screen.getByRole('button', { name: 'Add another customer' }))
    const second = screen.getByRole('group', { name: 'Customer 2' })
    await pick(user, second, 'Haji Nawaz')
    await user.click(await within(second).findByRole('button', { name: 'All' }))

    await user.click(screen.getByRole('button', { name: 'Post truck (70 bags)' }))
    await screen.findByText(/Truck PL1-TRK-000001 posted/)
    const body = JSON.parse(String(posts[0].init.body))
    expect(body.vehicleNumber).toBe('LHR-4455')
    expect(body.parts).toEqual([
      { customerId: 'a', lines: [{ lotId: 'lot-a', chamberId: 'c1', bags: 20 }], overrideDues: false, overrideReason: null },
      { customerId: 'b', lines: [{ lotId: 'lot-b', chamberId: 'c1', bags: 50 }], overrideDues: false, overrideReason: null },
    ])
  })
})
