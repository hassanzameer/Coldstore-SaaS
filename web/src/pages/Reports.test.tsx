import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { I18nProvider } from '../i18n/I18nProvider'
import { LanguageToggle } from '../components/LanguageToggle'
import { translator } from '../i18n/useT'
import { DashboardPage } from './DashboardPage'
import { ReportsPage } from './ReportsPage'

// These tests are about figures, not setup: sign in as someone who is not shown the getting-started checklist.
vi.mock('../auth/useAuth', () => ({ useAuth: () => ({ user: { id: 'me', tenantName: 'Test Store' }, hasRole: () => false }) }))

const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status, headers: { 'content-type': 'application/json' } })

function renderAt(path: string, element: React.ReactNode) {
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <I18nProvider>
        <MemoryRouter initialEntries={[path]}><LanguageToggle /><Routes><Route path="*" element={element} /></Routes></MemoryRouter>
      </I18nProvider>
    </QueryClientProvider>,
  )
}

const days = Array.from({ length: 30 }, (_, i) => ({ day: `2026-11-${String(i + 1).padStart(2, '0')}`, inwardBags: i === 3 ? 1200 : 0, outwardBags: i === 9 ? 200 : 0 }))
const dashboard = (money: boolean) => ({
  today: '2026-12-04', bagsInStore: 8250, capacityBags: 56000, occupancyPercent: 14.7, inwardBagsToday: 0, outwardBagsToday: 0,
  inwardBagsThisMonth: 950, outwardBagsThisMonth: 0, customersWithStock: 3, reservedBags: 300, last30Days: days,
  billedThisMonth: money ? 60000 : null, collectedThisMonth: money ? 20000 : null, receivables: money ? 40000 : null,
  topDebtors: money ? [{ customerId: 'c1', customerName: 'Muhammad Aslam', customerCode: 'C-0001', balance: 40000 }] : null,
})

describe('dashboard and reports', () => {
  afterEach(() => {
    vi.restoreAllMocks()
    localStorage.clear()
    document.documentElement.dir = 'ltr'
  })

  it('shows stock and money figures with the largest balances', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) =>
      String(input).endsWith('/api/dashboard') ? json(dashboard(true)) : json([]))
    renderAt('/', <DashboardPage />)
    expect(await screen.findByText('8,250')).toBeInTheDocument()
    expect(screen.getByText('Owed to you')).toBeInTheDocument()
    expect(screen.getByText('Muhammad Aslam')).toBeInTheDocument()
    expect(screen.getByText('Peak day: 1,200 bags')).toBeInTheDocument()
  })

  it('hides money from operators', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) =>
      String(input).endsWith('/api/dashboard') ? json(dashboard(false)) : json([]))
    renderAt('/', <DashboardPage />)
    expect(await screen.findByText('8,250')).toBeInTheDocument()
    expect(screen.queryByText('Owed to you')).not.toBeInTheDocument()
    expect(screen.queryByText('Largest balances')).not.toBeInTheDocument()
  })

  it('filters movements by date and type and pages through them', async () => {
    const urls: string[] = []
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      urls.push(url)
      if (url.includes('/api/reports/movements'))
        return json({ items: [{ occurredAt: '2026-11-04T04:00:00Z', type: 'Inward', documentNumber: 'OKR1-IN-000004', lotNumber: 'OKR1-IN-000004',
          customerName: 'Haji Nawaz', customerCode: 'C-0003', facilityCode: 'OKR1', chamberCode: 'C2', commodityName: 'Potato', bags: 3000 }], page: 1, pageSize: 50, total: 120 })
      return json([])
    })
    renderAt('/reports?tab=movements', <ReportsPage />)
    expect(await screen.findByText('Haji Nawaz')).toBeInTheDocument()
    expect(screen.getByText('+3,000')).toBeInTheDocument()
    const user = userEvent.setup()
    await user.selectOptions(screen.getByLabelText('Type'), 'Outward')
    await waitFor(() => expect(urls.some((u) => u.includes('type=Outward') && u.includes('page=1'))).toBe(true))
    await user.click(await screen.findByRole('button', { name: 'Next' }))
    await waitFor(() => expect(urls.some((u) => u.includes('type=Outward') && u.includes('page=2'))).toBe(true))
    expect(screen.getByText('Page 2 of 3')).toBeInTheDocument()
  })

  it('switches to Urdu, right to left, and remembers the choice', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) =>
      String(input).endsWith('/api/dashboard') ? json(dashboard(true)) : json([]))
    renderAt('/', <DashboardPage />)
    await screen.findByText('Owed to you')
    await userEvent.click(screen.getByRole('button', { name: 'اردو' }))
    expect(await screen.findByText('آپ کی واجب الوصول رقم')).toBeInTheDocument()
    expect(document.documentElement.dir).toBe('rtl')
    expect(document.documentElement.lang).toBe('ur')
    expect(localStorage.getItem('coldstore.lang')).toBe('ur')
  })
})

describe('translator', () => {
  it('fills placeholders and falls back to English', () => {
    const t = translator('ur')
    expect(t('Total: {n} bags', { n: '1,200' })).toBe('کل: 1,200 بوریاں')
    expect(t('A string nobody translated')).toBe('A string nobody translated')
    expect(translator('en')('Page {a} of {b}', { a: 2, b: 3 })).toBe('Page 2 of 3')
  })
})
