import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react'
import { api, setAccessToken, setUnauthorizedHandler } from '../api/client'
import type { AuthResponse } from '../api/types'
import { AuthContext, type AuthState } from './useAuth'
import { loadSession, saveSession } from './storage'


export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<AuthResponse | null>(() => {
    const s = loadSession()
    setAccessToken(s?.accessToken ?? null)
    return s
  })

  const apply = useCallback((s: AuthResponse | null) => {
    setAccessToken(s?.accessToken ?? null)
    saveSession(s)
    setSession(s)
  }, [])

  const logout = useCallback(() => apply(null), [apply])

  useEffect(() => {
    setUnauthorizedHandler(logout)
    return () => setUnauthorizedHandler(null)
  }, [logout])

  const login = useCallback(
    async (email: string, password: string) => {
      const res = await api<AuthResponse>('/api/auth/login', { method: 'POST', body: JSON.stringify({ email, password }) })
      apply(res)
    },
    [apply],
  )

  const value = useMemo<AuthState>(
    () => ({
      user: session?.user ?? null,
      login,
      logout,
      hasRole: (...roles) => roles.some((r) => session?.user.roles.includes(r)),
      can: (right) => session?.user.rights?.includes(right) ?? false,
    }),
    [session, login, logout],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
