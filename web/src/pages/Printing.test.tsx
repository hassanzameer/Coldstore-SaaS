import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { jpegSize, jpegToPdf } from '../lib/pdf'
import { GettingStarted } from '../components/GettingStarted'
import { PrintSlipPage } from './PrintSlipPage'
import { toSlip } from '../lib/slips'
import { StockToolsPage } from './StockToolsPage'
import type { OwnershipTransfer } from '../api/types'

vi.mock('../auth/useAuth', () => ({
  useAuth: () => ({ user: { id: 'me', tenantName: 'Test Store' }, hasRole: () => true }),
}))

const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status, headers: { 'content-type': 'application/json' } })
type Handler = (url: string, init?: RequestInit) => Response | undefined

function mount(page: React.ReactNode, handler: Handler, path = '/') {
  const posts: { url: string; body: unknown }[] = []
  vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
    const url = String(input)
    if (init?.method === 'POST') posts.push({ url, body: init.body ? JSON.parse(String(init.body)) : null })
    return handler(url, init) ?? json({}, 404)
  })
  const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(<QueryClientProvider client={qc}><MemoryRouter initialEntries={[path]}>{page}</MemoryRouter></QueryClientProvider>)
  return posts
}

afterEach(() => vi.restoreAllMocks())

// A tiny stand-in for a JPEG: start-of-image, a start-of-frame giving 40 × 30 pixels, end-of-image.
const fakeJpeg = new Uint8Array([0xff, 0xd8, 0xff, 0xc0, 0x00, 0x11, 0x08, 0x00, 0x1e, 0x00, 0x28, 0x03, 1, 0x22, 0, 2, 0x11, 1, 3, 0x11, 1, 0xff, 0xd9])

describe('PDF for WhatsApp', () => {
  it('reads the picture size and writes a PDF whose cross-reference table points at its objects', () => {
    expect(jpegSize(fakeJpeg)).toEqual({ width: 40, height: 30 })
    const pdf = jpegToPdf(fakeJpeg, 40, 30, 'Inward gate pass PL1-IN-000001')
    const text = new TextDecoder('latin1').decode(pdf)
    expect(text.startsWith('%PDF-1.4')).toBe(true)
    expect(text.trimEnd().endsWith('%%EOF')).toBe(true)
    expect(text).toContain('/Width 40 /Height 30')
    const startxref = Number(/startxref\n(\d+)/.exec(text)![1])
    const xref = text.slice(startxref)
    expect(xref.startsWith('xref')).toBe(true)
    const offsets = [...xref.matchAll(/(\d{10}) 00000 n/g)].map((m) => Number(m[1]))
    expect(offsets).toHaveLength(6)
    offsets.forEach((o, i) => expect(text.slice(o, o + 7)).toBe(`${i + 1} 0 obj`))
  })
})

const purchase: OwnershipTransfer = {
  id: 't1', number: 'PL1-TRF-000007', transferredAt: '2026-12-05T05:00:00Z', facilityId: 'f1', facilityName: 'Plant',
  fromCustomerId: 'c1', fromCustomerName: 'Muhammad Aslam', fromCustomerCode: 'C-0001', toCustomerId: 's', toCustomerName: 'Test Store (own stock)',
  toCustomerCode: 'STORE', rentPaidBy: 'Seller', agreedPrice: 50000, remarks: null, duesOverridden: false, duesAtIssue: 0, duesOverrideReason: null,
  status: 'Posted', cancelledAt: null, cancelReason: null, totalBags: 100,
  lines: [{ fromLotId: 'l1', fromLotNumber: 'PL1-IN-000001', toLotId: 'l2', toLotNumber: 'PL1-TRF-000007', chamberId: 'ch', chamberCode: 'C2', bags: 100 }],
  seasonRentAtIssue: 30000, isStorePurchase: true, cashPaidOut: 15000,
}

describe('Printable slips', () => {
  it('a store purchase slip shows the price, what it cleared and the cash paid', () => {
    const s = toSlip('transfer', purchase)
    const field = (name: string) => s.fields.find(([e]) => e === name)?.[2]
    expect(field('Price')).toBe('Rs 50,000')
    expect(field('Set against dues')).toBe('Rs 35,000')
    expect(field('Paid in cash')).toBe('Rs 15,000')
    expect(s.parties[1][2]).toContain('The cold store')
  })

  it('prints a bilingual payment receipt with its number, amount and a QR code', async () => {
    mount(<Routes><Route path="/print/:kind/:id" element={<PrintSlipPage />} /></Routes>, (url) => {
      if (url.endsWith('/api/payments/p1')) return json({
        id: 'p1', number: 'RCPT-000045', customerId: 'c1', customerName: 'Muhammad Aslam', customerCode: 'C-0001', amount: 12500,
        receivedOn: '2026-12-05', method: 'JazzCash', reference: 'TX-88', notes: null, status: 'Posted', voidReason: null,
      })
    }, '/print/receipt/p1')
    expect(await screen.findByText('Payment receipt')).toBeTruthy()
    expect(screen.getByText('وصولی کی رسید')).toBeTruthy()
    expect(screen.getByText('Rs 12,500')).toBeTruthy()
    expect(screen.getAllByText('RCPT-000045').length).toBeGreaterThan(0)
    expect(screen.getByRole('button', { name: 'Share PDF (WhatsApp)' })).toBeTruthy()
    expect(await screen.findByAltText('QR code for RCPT-000045', {}, { timeout: 3000 })).toBeTruthy()
  })

  it('marks a voided advance voucher', async () => {
    mount(<Routes><Route path="/print/:kind/:id" element={<PrintSlipPage />} /></Routes>, (url) => {
      if (url.endsWith('/api/advances/a1')) return json({
        id: 'a1', number: 'ADV-000012', customerId: 'c1', customerName: 'Muhammad Aslam', customerCode: 'C-0001', amount: 5000,
        givenOn: '2026-12-01', method: 'Cash', notes: 'fertiliser', status: 'Void', voidReason: 'typo',
      })
    }, '/print/advance/a1')
    expect(await screen.findByText('Advance voucher')).toBeTruthy()
    expect(screen.getByText('VOID · منسوخ')).toBeTruthy()
  })
})

describe('The store buys bags for cash', () => {
  it('shows what the price clears and what is paid in cash, and posts a store purchase', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true)
    const lot = { id: 'l1', number: 'PL1-IN-000001', commodityName: 'Potato', bagMark: null, chambers: [{ chamberId: 'ch', chamberCode: 'C2', bags: 300, reserved: 0 }] }
    const posts = mount(<Routes><Route path="/stock/*" element={<StockToolsPage />} /></Routes>, (url, init) => {
      if (url.endsWith('/api/occupancy')) return json([{ facilityId: 'f1', name: 'Plant', code: 'PL1', capacityBags: 0, occupiedBags: 0, percent: null, chambers: [] }])
      if (url.endsWith('/api/ownership-transfers') && init?.method === 'POST') return json(purchase, 201)
      if (url.includes('/api/ownership-transfers')) return json({ items: [], page: 1, pageSize: 50, total: 0 })
      if (url.endsWith('/rent-quote')) return json({ balance: 5000, earlierSeasonRent: 0, seasonRentOnTheseBags: 30000, toCollect: 35000 })
      if (url.includes('/api/customers')) return json({ items: [{ id: 'c1', code: 'C-0001', name: 'Muhammad Aslam', type: 'Farmer', isActive: true }], page: 1, pageSize: 8, total: 1 })
      if (url.includes('/api/lots')) return json({ items: [lot], page: 1, pageSize: 200, total: 1 })
    }, '/stock/sales')
    await screen.findByText('Sell bags inside the store')
    await userEvent.type(screen.getAllByRole('searchbox')[0] ?? screen.getAllByRole('textbox')[0], 'Asl')
    await userEvent.click(await screen.findByText('Muhammad Aslam'))
    await userEvent.type(await screen.findByLabelText('Bags from PL1-IN-000001 C2'), '100')
    await userEvent.click(screen.getByLabelText('The store buys for cash'))
    expect(screen.queryByText(/Stored bags are security/)).toBeNull() // dues do not block: the price settles them
    await userEvent.type(screen.getByLabelText(/Price the store pays/), '50000')
    const settle = await screen.findByRole('status', { name: 'Settlement' })
    expect(within(settle).getByText('Rs 35,000')).toBeTruthy()
    expect(within(settle).getByText('Rs 15,000')).toBeTruthy()
    await userEvent.click(screen.getByRole('button', { name: 'Store buys 100 bags' }))
    const sent = posts.find((p) => p.url === '/api/ownership-transfers')
    expect(sent?.body).toMatchObject({ storeBuys: true, rentPaidBy: 'Seller', agreedPrice: 50000, fromCustomerId: 'c1', overrideDues: false })
    expect(await screen.findByText(/Pay Rs 15,000 in cash/)).toBeTruthy()
  })
})

describe('Getting started', () => {
  const page = (overrides: Partial<Record<string, unknown>>) => (url: string) => {
    const data: Record<string, unknown> = {
      '/api/facilities': [{ id: 'f1', chamberCount: 2 }], '/api/commodities': [{ id: 'k1' }], '/api/rates': [],
      '/api/customers?pageSize=1': { items: [], page: 1, pageSize: 1, total: 0 },
      '/api/inward-passes?pageSize=1': { items: [], page: 1, pageSize: 1, total: 0 }, ...overrides,
    }
    return url in data ? json(data[url]) : undefined
  }

  it('lists the setup steps, ticks what is done and points at the next one', async () => {
    mount(<GettingStarted />, page({}))
    expect(await screen.findByText('Getting started')).toBeTruthy()
    expect(screen.getByText('2 of 5 done. Staff logins and season dates are under Setup.')).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Set your rent rates' }).getAttribute('href')).toBe('/rates')
    expect(screen.queryByRole('link', { name: 'Add what you store' })).toBeNull()
  })

  it('disappears once the first inward pass is recorded', async () => {
    mount(<GettingStarted />, page({
      '/api/rates': [{ id: 'r1' }], '/api/customers?pageSize=1': { items: [], page: 1, pageSize: 1, total: 3 },
      '/api/inward-passes?pageSize=1': { items: [], page: 1, pageSize: 1, total: 1 },
    }))
    await new Promise((r) => setTimeout(r, 50))
    expect(screen.queryByText('Getting started')).toBeNull()
  })
})
