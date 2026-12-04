import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { BillingPage } from './BillingPage'
import { CustomerAccountPage } from './CustomerAccountPage'

vi.mock('../auth/useAuth', () => ({
  useAuth: () => ({ user: { tenantName: 'Demo' }, hasRole: () => true }),
}))

const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status, headers: { 'content-type': 'application/json' } })

function renderAt(path: string, element: React.ReactNode, route: string) {
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MemoryRouter initialEntries={[path]}><Routes><Route path={route} element={element} /></Routes></MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('billing', () => {
  afterEach(() => vi.restoreAllMocks())

  it('runs billing for the chosen month and reports lots without a rate', async () => {
    const posts: unknown[] = []
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = String(input)
      if (url.includes('/api/billing/runs')) {
        posts.push(JSON.parse(String(init!.body)))
        return json({ periodStart: '2026-11-01', periodEnd: '2026-11-30', invoicesCreated: 2, totalBilled: 96000, lotsWithoutRate: ['OKR1-IN-000009'], storageChargesDeferred: false, invoices: [] })
      }
      if (url.includes('/api/invoices')) return json({ items: [], page: 1, pageSize: 200, total: 0 })
      return json({}, 404)
    })
    renderAt('/billing', <BillingPage />, '/billing')
    const user = userEvent.setup()
    await user.selectOptions(screen.getByLabelText('Month'), '11')
    await user.clear(screen.getByLabelText('Year'))
    await user.type(screen.getByLabelText('Year'), '2026')
    await user.click(screen.getByRole('button', { name: 'Bill November 2026' }))

    await screen.findByText(/2 invoice\(s\) created, Rs 96,000 in total/)
    expect(screen.getByText(/OKR1-IN-000009/)).toBeTruthy()
    expect(posts).toEqual([{ year: 2026, month: 11 }])
  })

  it('records a payment with an idempotency key and shows the running balance', async () => {
    const posts: RequestInit[] = []
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = String(input)
      if (url.endsWith('/api/payments') && init?.method === 'POST') {
        posts.push(init)
        return json({ number: 'RCPT-000001', amount: 20000 }, 201)
      }
      if (url.includes('/statement')) return json({
        customerId: 'c1', customerName: 'Muhammad Aslam', customerCode: 'C-0001', openingBalance: 0, closingBalance: 60000,
        lines: [{ id: 'e1', occurredOn: '2026-11-30', type: 'Invoice', documentNumber: 'INV-2026-000001', documentId: 'i1', description: 'Invoice for November 2026', debit: 60000, credit: 0, balance: 60000 }],
      })
      return json({}, 404)
    })
    renderAt('/customers/c1/account', <CustomerAccountPage />, '/customers/:id/account')
    await screen.findByText('Owes Rs 60,000')
    const user = userEvent.setup()
    const form = screen.getByRole('form', { name: 'Receive payment' })
    await user.type(form.querySelector('input[type=number]')!, '20000')
    await user.click(screen.getByRole('button', { name: 'Record payment' }))

    await screen.findByText('RCPT-000001: Rs 20,000 recorded.')
    await waitFor(() => expect(posts).toHaveLength(1))
    expect(JSON.parse(String(posts[0].body))).toMatchObject({ customerId: 'c1', amount: 20000, method: 'Cash' })
    expect(new Headers(posts[0].headers).get('Idempotency-Key')).toBeTruthy()
  })
})
