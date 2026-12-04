import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import App from '../App'
import { AuthProvider } from '../auth/AuthContext'

const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status, headers: { 'content-type': 'application/json' } })

describe('sign-up', () => {
  afterEach(() => {
    vi.restoreAllMocks()
    localStorage.clear()
  })

  it('creates the cold store, signs in and goes to facilities', async () => {
    const bodies: Record<string, unknown> = {}
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = String(input)
      if (init?.body) bodies[url] = JSON.parse(String(init.body))
      if (url.endsWith('/api/auth/register') || url.endsWith('/api/auth/login'))
        return json({ accessToken: 'tk', expiresAt: new Date(Date.now() + 3_600_000).toISOString(),
          user: { id: 'u1', email: 'owner@sahiwal.pk', fullName: 'Rana Asif', tenantId: 't9', tenantName: 'Sahiwal Cold Store', roles: ['Owner'] } }, 201)
      if (url.endsWith('/api/facilities')) return json([])
      if (url.endsWith('/api/subscription'))
        return json({ plan: { code: 'starter', name: 'Starter', maxFacilities: 1, maxChambers: 6, maxUsers: 5, monthlyPricePkr: 4999 }, facilities: 0, chambers: 0, users: 1 })
      return json({}, 404)
    })
    render(
      <QueryClientProvider client={new QueryClient()}>
        <MemoryRouter initialEntries={['/register']}><AuthProvider><App /></AuthProvider></MemoryRouter>
      </QueryClientProvider>,
    )
    const user = userEvent.setup()
    await user.type(screen.getByLabelText('Cold store name'), 'Sahiwal Cold Store')
    await user.type(screen.getByLabelText('Your name'), 'Rana Asif')
    await user.type(screen.getByLabelText('Email'), 'owner@sahiwal.pk')
    await user.type(screen.getByLabelText('Password'), 'Passw0rd!x')
    await user.click(screen.getByRole('button', { name: 'Create account' }))
    expect(await screen.findByText('Sahiwal Cold Store')).toBeInTheDocument()
    expect(bodies['/api/auth/register']).toMatchObject({ businessName: 'Sahiwal Cold Store', ownerName: 'Rana Asif', email: 'owner@sahiwal.pk', phone: null })
  })
})
