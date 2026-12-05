import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { AdminTenantDetail, AdminTenantRow } from '../../api/types'
import { AdminTenantPage } from './AdminTenantPage'
import { AdminTenantsPage } from './AdminTenantsPage'

const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status, headers: { 'content-type': 'application/json' } })

const row: AdminTenantRow = {
  id: 't1', name: 'Okara Cold Storage', slug: 'okara', city: 'Okara', phone: null, planId: 'p1', planCode: 'starter', planName: 'Starter',
  planPricePkr: 4999, status: 'Active', health: 'Overdue', trialEndsAt: null, paidUntil: null, lastPaymentOn: null, users: 3, facilities: 1,
  bagsInStore: 8250, lastLoginAt: null, createdAt: '2026-11-01T00:00:00Z',
}
const detail = (over: Partial<AdminTenantDetail> = {}): AdminTenantDetail => ({
  tenant: row, ownerName: 'Rana Asif', ownerEmail: 'owner@okara.pk', suspendedReason: null,
  usage: [{ item: 'facilities', used: 1, max: 1 }, { item: 'chambers', used: 8, max: 6 }, { item: 'users', used: 3, max: 5 }],
  payments: [], history: [], ...over,
})

function renderAt(path: string, route: string, element: React.ReactNode) {
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MemoryRouter initialEntries={[path]}><Routes><Route path={route} element={element} /></Routes></MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('platform admin', () => {
  afterEach(() => vi.restoreAllMocks())

  it('lists cold stores with their status and filters by it', async () => {
    const urls: string[] = []
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      urls.push(url)
      if (url.includes('/api/admin/summary'))
        return json({ tenants: 1, onTrial: 0, trialEnded: 0, paidUp: 0, overdue: 1, suspended: 0, trialsEndingIn7Days: 0, monthlyRecurringPkr: 4999, collectedThisMonthPkr: 0 })
      return json({ items: [row], page: 1, pageSize: 50, total: 1 })
    })
    renderAt('/', '/', <AdminTenantsPage />)
    expect(await screen.findByText('Okara Cold Storage')).toBeInTheDocument()
    expect(screen.getAllByText('Overdue').length).toBeGreaterThan(0)
    expect(screen.getByText('Never paid')).toBeInTheDocument()
    await userEvent.selectOptions(screen.getByLabelText('Filter by status'), 'TrialEnded')
    await waitFor(() => expect(urls.some((u) => u.includes('health=TrialEnded'))).toBe(true))
  })

  it('records a payment for whole months with an idempotency key and flags usage over the plan', async () => {
    let sent: { body: Record<string, unknown>; key: string | null } | null = null
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = String(input)
      if (url.endsWith('/api/admin/plans')) return json([])
      if (url.endsWith('/payments')) {
        sent = { body: JSON.parse(String(init!.body)), key: new Headers(init!.headers).get('Idempotency-Key') }
        return json(detail({ tenant: { ...row, health: 'PaidUp', paidUntil: '2027-03-03' } }))
      }
      return json(detail())
    })
    renderAt('/admin/tenants/t1', '/admin/tenants/:id', <AdminTenantPage />)
    expect(await screen.findByText('Over the plan limit')).toBeInTheDocument()
    const user = userEvent.setup()
    await user.selectOptions(screen.getByLabelText('Months'), '3')
    await user.type(screen.getByLabelText('Bank transaction ID'), 'JC-1')
    await user.click(screen.getByRole('button', { name: 'Record Rs 14,997' }))
    await screen.findByText('Payment recorded.')
    expect(sent!.body).toMatchObject({ months: 3, amount: 14997, method: 'BankTransfer', reference: 'JC-1' })
    expect(sent!.key).toBeTruthy()
    expect(screen.getByText('Paid up')).toBeInTheDocument()
  })

  it('needs a reason before suspending', async () => {
    let suspended = false
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url.endsWith('/api/admin/plans')) return json([])
      if (url.endsWith('/suspend')) {
        suspended = true
        return json(detail({ tenant: { ...row, status: 'Suspended', health: 'Suspended' }, suspendedReason: 'Unpaid for 2 months' }))
      }
      return json(detail())
    })
    renderAt('/admin/tenants/t1', '/admin/tenants/:id', <AdminTenantPage />)
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Suspend account…' }))
    const go = screen.getByRole('button', { name: /^Suspend:/ })
    expect(go).toBeDisabled()
    await user.type(screen.getByLabelText('Reason to suspend'), 'Unpaid for 2 months')
    await user.click(go)
    expect(await screen.findByRole('button', { name: 'Reactivate account' })).toBeInTheDocument()
    expect(suspended).toBe(true)
  })
})
