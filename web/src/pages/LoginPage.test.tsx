import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import App from '../App'
import { AuthProvider } from '../auth/AuthContext'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'

function renderApp() {
  return render(
    <QueryClientProvider client={new QueryClient()}>
      <MemoryRouter initialEntries={['/login']}>
        <AuthProvider>
          <App />
        </AuthProvider>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status, headers: { 'content-type': 'application/json' } })

describe('login', () => {
  afterEach(() => {
    vi.restoreAllMocks()
    localStorage.clear()
  })

  it('shows the API error on bad credentials', async () => {
    vi.spyOn(globalThis, 'fetch').mockResolvedValue(json({ title: 'Email or password is incorrect.', code: 'invalid_credentials' }, 401))
    renderApp()
    await userEvent.type(screen.getByLabelText('Email'), 'owner@demo.pk')
    await userEvent.type(screen.getByLabelText('Password'), 'wrong')
    await userEvent.click(screen.getByRole('button', { name: 'Sign in' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('Email or password is incorrect.')
  })

  it('signs in and shows occupancy for the tenant', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url.endsWith('/api/auth/login'))
        return json({
          accessToken: 't0k3n',
          expiresAt: new Date(Date.now() + 3_600_000).toISOString(),
          user: { id: 'u1', email: 'owner@demo.pk', fullName: 'Demo Owner', tenantId: 't1', tenantName: 'Demo Cold Storage', roles: ['Owner'] },
        })
      if (url.endsWith('/api/occupancy'))
        return json([{ facilityId: 'f1', name: 'Okara Plant 1', code: 'OKR1', capacityBags: 48000, occupiedBags: 12000, percent: 25, chambers: [] }])
      if (url.endsWith('/api/facilities'))
        return json([{ id: 'f1', name: 'Okara Plant 1', code: 'OKR1', type: 'ColdStorage', city: 'Okara', address: null, phone: null, isActive: true, chamberCount: 4, capacityBags: 48000 }])
      if (url.endsWith('/api/subscription'))
        return json({ plan: { code: 'pro', name: 'Pro', maxFacilities: 5, maxChambers: 50, maxUsers: 30, monthlyPricePkr: 14999 }, facilities: 1, chambers: 4, users: 3 })
      return json({}, 404)
    })

    renderApp()
    await userEvent.type(screen.getByLabelText('Email'), 'owner@demo.pk')
    await userEvent.type(screen.getByLabelText('Password'), 'Demo@12345')
    await userEvent.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByText('Okara Plant 1')).toBeInTheDocument()
    expect(screen.getByText('Demo Cold Storage')).toBeInTheDocument()
    const facilitiesCall = fetchMock.mock.calls.find(([u]) => String(u).endsWith('/api/occupancy'))!
    expect(new Headers(facilitiesCall[1]?.headers).get('authorization')).toBe('Bearer t0k3n')
  })
})
