import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, within } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { Layout } from './Layout'
import { isActive, tenantNav } from './nav'

let roles: string[] = []
vi.mock('../auth/useAuth', () => ({
  useAuth: () => ({ user: { id: 'me', fullName: 'Demo Owner', email: 'o@x.pk', tenantId: 't1', tenantName: 'Test Store', roles },
    logout: () => {}, hasRole: (...r: string[]) => r.some((x) => roles.includes(x)) }),
}))

const json = (body: unknown) => new Response(JSON.stringify(body), { status: 200, headers: { 'content-type': 'application/json' } })

function renderAt(path: string) {
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MemoryRouter initialEntries={[path]}><Routes><Route path="*" element={<Layout />} /></Routes></MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('sidebar navigation', () => {
  afterEach(() => vi.restoreAllMocks())

  it('groups every module and shows money pages to an owner', () => {
    roles = ['Owner']
    vi.spyOn(globalThis, 'fetch').mockImplementation(async () => json([]))
    renderAt('/billing')
    const nav = screen.getByRole('complementary', { name: 'Main menu' })
    for (const g of ['Overview', 'Operations', 'Inventory', 'Business', 'Analytics', 'Administration']) expect(within(nav).getAllByText(g).length).toBeGreaterThan(0)
    for (const l of ['Dashboard', 'Inward', 'Outward', 'Stock in store', 'Customers', 'Accounts', 'Billing', 'Cheques', 'Reports', 'Facilities', 'Setup'])
      expect(within(nav).getByRole('link', { name: l })).toBeInTheDocument()
    expect(within(nav).getByRole('link', { name: 'Billing' })).toHaveAttribute('aria-current', 'page')
  })

  it('hides billing, accounts and cheques from a gate operator', () => {
    roles = ['Operator']
    vi.spyOn(globalThis, 'fetch').mockImplementation(async () => json([]))
    renderAt('/')
    const nav = screen.getByRole('complementary', { name: 'Main menu' })
    for (const l of ['Accounts', 'Billing', 'Cheques']) expect(within(nav).queryByRole('link', { name: l })).not.toBeInTheDocument()
    expect(within(nav).getByRole('link', { name: 'Inward' })).toBeInTheDocument()
  })

  it('keeps the right item highlighted on sub-pages', () => {
    const item = (to: string) => tenantNav.flatMap((g) => g.items).find((i) => i.to === to)!
    expect(isActive(item('/outward'), '/reservations')).toBe(true)
    expect(isActive(item('/billing'), '/invoices/abc')).toBe(true)
    expect(isActive(item('/accounts'), '/customers/abc/account')).toBe(true)
    expect(isActive(item('/customers'), '/customers/abc/account')).toBe(false)
    expect(isActive(item('/'), '/inward')).toBe(false)
  })
})
