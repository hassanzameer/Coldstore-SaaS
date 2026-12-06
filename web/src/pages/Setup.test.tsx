import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { maskCnic } from '../lib/format'
import { CollectionsPage } from './CollectionsPage'
import { StaffPage } from './setup/StaffPage'
import { AccountPage } from './setup/AccountPage'
import { CommoditiesPage } from './setup/CommoditiesPage'
import { StockToolsPage } from './StockToolsPage'

const auth = vi.hoisted(() => ({ roles: ['Owner'] as string[] }))
vi.mock('../auth/useAuth', () => ({
  useAuth: () => ({ user: { id: 'me', tenantName: 'Test Store' }, hasRole: (...r: string[]) => r.some((x) => auth.roles.includes(x)) }),
}))

const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status, headers: { 'content-type': 'application/json' } })
type Handler = (url: string, init?: RequestInit) => Response | undefined

function mount(page: React.ReactNode, handler: Handler, path = '/') {
  const posts: { url: string; body: unknown }[] = []
  vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
    const url = String(input)
    if (init?.method === 'POST' || init?.method === 'PUT') posts.push({ url, body: init.body ? JSON.parse(String(init.body)) : null })
    return handler(url, init) ?? json({}, 404)
  })
  const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(<QueryClientProvider client={qc}><MemoryRouter initialEntries={[path]}>{page}</MemoryRouter></QueryClientProvider>)
  return posts
}

afterEach(() => { vi.restoreAllMocks(); auth.roles = ['Owner'] })

const staff = [
  { id: 'me', email: 'owner@x.pk', fullName: 'The Owner', phone: null, isActive: true, roles: ['Owner'], lastLoginAt: null },
  { id: 'u2', email: 'gate@x.pk', fullName: 'Gate Munshi', phone: null, isActive: true, roles: ['Operator'], lastLoginAt: null },
  { id: 'u3', email: 'co@x.pk', fullName: 'Co Owner', phone: null, isActive: true, roles: ['Owner'], lastLoginAt: null },
]

describe('Staff page', () => {
  it('adds a staff user with a role and never offers actions on your own account', async () => {
    const posts = mount(<StaffPage />, (url, init) => {
      if (url.endsWith('/api/users') && init?.method === 'POST') return json(staff[1], 201)
      if (url.endsWith('/api/users')) return json(staff)
    })
    const own = await screen.findByText('The Owner')
    expect(within(own.closest('tr')!).queryByText('Deactivate')).toBeNull()
    expect(within(screen.getByText('Gate Munshi').closest('tr')!).getByText('Deactivate')).toBeTruthy()

    const form = screen.getByRole('form', { name: 'Add staff' })
    await userEvent.type(within(form).getByLabelText('Full name'), 'New Munshi')
    await userEvent.type(within(form).getByLabelText('Email'), 'new@x.pk')
    await userEvent.type(within(form).getByLabelText('Starting password'), 'Start@123')
    await userEvent.selectOptions(within(form).getByLabelText(/Role/), 'Accountant')
    await userEvent.click(within(form).getByRole('button', { name: 'Add staff' }))
    expect(posts[0]).toMatchObject({ url: '/api/users', body: { fullName: 'New Munshi', email: 'new@x.pk', role: 'Accountant' } })
  })

  it('an admin cannot change an owner or offer the Owner role', async () => {
    auth.roles = ['Admin']
    mount(<StaffPage />, (url) => (url.endsWith('/api/users') ? json(staff) : undefined))
    const coOwner = await screen.findByText('Co Owner')
    expect(within(coOwner.closest('tr')!).queryByText('Change role')).toBeNull()
    const roleSelect = within(screen.getByRole('form', { name: 'Add staff' })).getByLabelText(/Role/)
    expect(within(roleSelect).queryByRole('option', { name: 'Owner' })).toBeNull()
  })
})

describe('Commodities page', () => {
  it('adds a commodity so the first inward pass can be posted', async () => {
    const posts = mount(<CommoditiesPage />, (url, init) => {
      if (init?.method === 'POST') return json({ id: 'c' }, 201)
      if (url.includes('/api/commodities')) return json([])
    })
    expect(await screen.findByText(/No commodities yet/)).toBeTruthy()
    await userEvent.type(screen.getByLabelText('Name'), 'Potato')
    await userEvent.type(screen.getByLabelText('Variety'), 'Seed')
    await userEvent.click(screen.getByRole('button', { name: 'Save' }))
    expect(posts[0]).toMatchObject({ url: '/api/commodities', body: { name: 'Potato', variety: 'Seed', isActive: true } })
  })
})

describe('Bounced cheque', () => {
  it('requires choosing who owes back a paid-out share before voiding', async () => {
    const col = {
      id: 'k1', number: 'COL-000001', payerName: 'Malik Traders', payerCustomerId: null, amount: 100000, receivedOn: '2026-12-01', method: 'Cheque',
      reference: 'CHQ 1', notes: null, status: 'Posted', voidReason: null, creditedToAccounts: 40000, paidOut: 60000,
      shares: [{ customerId: 'a', customerName: 'Aslam', customerCode: 'C-1', amount: 40000, handling: 'CreditToAccount', paidOutHow: null },
        { customerId: 'b', customerName: 'Nawaz', customerCode: 'C-2', amount: 60000, handling: 'PaidOut', paidOutHow: 'cash' }],
    }
    const posts = mount(<CollectionsPage />, (url, init) => {
      if (init?.method === 'POST') return json({ ...col, status: 'Void' })
      if (url.includes('/api/collections')) return json({ items: [col], page: 1, pageSize: 50, total: 1 })
    })
    await userEvent.click(await screen.findByRole('button', { name: 'Void' }))
    await userEvent.type(screen.getByLabelText('Reason to void'), 'Cheque bounced')
    const submit = screen.getAllByRole('button', { name: 'Void' }).at(-1)!
    expect((submit as HTMLButtonElement).disabled).toBe(true)
    expect((screen.getByLabelText(/The payer/) as HTMLInputElement).disabled).toBe(true) // payer is not a customer
    await userEvent.click(screen.getByLabelText('The parties who were paid'))
    await userEvent.click(submit)
    expect(posts[0]).toMatchObject({ url: '/api/collections/k1/void', body: { reason: 'Cheque bounced', recovery: 'FromParties' } })
  })
})

describe('In-store sale', () => {
  it('asks who pays rent, defaults to the buyer, and blocks a seller with dues', async () => {
    const person = (id: string, name: string) => ({ id, code: `C-${id}`, name, fatherName: null, village: null, nameUr: null, cnic: null, phone: null, city: null, type: 'Farmer', isActive: true })
    mount(<Routes><Route path="/stock/*" element={<StockToolsPage />} /></Routes>, (url) => {
      if (url.endsWith('/api/occupancy')) return json([{ facilityId: 'f1', name: 'Plant', code: 'PL1', capacityBags: 0, occupiedBags: 0, percent: null, chambers: [] }])
      if (url.includes('/api/ownership-transfers')) return json({ items: [], page: 1, pageSize: 50, total: 0 })
      if (url.endsWith('/rent-quote')) return json({ balance: 25000, earlierSeasonRent: 0, seasonRentOnTheseBags: 0, toCollect: 25000 })
      if (url.includes('/api/customers')) return json({ items: [person('a', 'Muhammad Aslam')], page: 1, pageSize: 8, total: 1 })
      if (url.includes('/api/lots')) return json({ items: [], page: 1, pageSize: 200, total: 0 })
    }, '/stock/sales')
    expect(await screen.findByText('Sell bags inside the store')).toBeTruthy()
    expect((screen.getByLabelText('Buyer, when the bags go out') as HTMLInputElement).checked).toBe(true)
    await userEvent.type(screen.getAllByRole('searchbox')[0] ?? screen.getAllByRole('textbox')[0], 'Asl')
    await userEvent.click(await screen.findByText('Muhammad Aslam'))
    expect(await screen.findByText(/Stored bags are security/)).toBeTruthy()
    expect(screen.getByLabelText('Override and record the reason')).toBeTruthy()
  })
})

describe('Slips', () => {
  it('masks the middle of a CNIC', () => {
    expect(maskCnic('3520212345671')).toBe('35202-*****67-1')
    expect(maskCnic(null)).toBeNull()
  })
})

describe('change password', () => {
  afterEach(() => vi.restoreAllMocks())
  it('needs matching new passwords, sends the change, and Reset clears every field', async () => {
    const posts = mount(<AccountPage />, (url) => (url.endsWith('/api/auth/change-password') ? new Response(null, { status: 204 }) : undefined))
    const user = userEvent.setup()
    const submit = screen.getByRole('button', { name: 'Change Password' })
    await user.type(screen.getByPlaceholderText('Current Password'), 'old-secret')
    await user.type(screen.getByPlaceholderText('New Password'), 'new-secret-1')
    await user.type(screen.getByPlaceholderText('Confirm New Password'), 'different')
    expect(screen.getByText('The two new passwords differ.')).toBeInTheDocument()
    expect(submit).toBeDisabled()
    await user.click(screen.getByRole('button', { name: 'Reset' }))
    for (const name of ['Current Password', 'New Password', 'Confirm New Password']) expect(screen.getByPlaceholderText(name)).toHaveValue('')
    await user.type(screen.getByPlaceholderText('Current Password'), 'old-secret')
    await user.type(screen.getByPlaceholderText('New Password'), 'new-secret-1')
    await user.type(screen.getByPlaceholderText('Confirm New Password'), 'new-secret-1')
    await user.click(submit)
    expect(await screen.findByText('Password changed.')).toBeInTheDocument()
    expect(posts).toEqual([{ url: '/api/auth/change-password', body: { currentPassword: 'old-secret', newPassword: 'new-secret-1' } }])
  })
})
