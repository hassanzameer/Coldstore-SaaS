import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react'
import { api, setToken } from './api'
import { secureStorage } from './secureStorage'
import type { AuthResponse, CurrentUser } from './types'

const KEY = 'coldstore.session'

interface AuthState {
  ready: boolean
  user: CurrentUser | null
  login: (email: string, password: string) => Promise<void>
  logout: () => Promise<void>
}

const AuthContext = createContext<AuthState | null>(null)

export function AuthProvider({ children }: { children: ReactNode }) {
  const [ready, setReady] = useState(false)
  const [session, setSession] = useState<AuthResponse | null>(null)

  useEffect(() => {
    secureStorage
      .get(KEY)
      .then((raw) => {
        const s = raw ? (JSON.parse(raw) as AuthResponse) : null
        if (s && new Date(s.expiresAt) > new Date()) {
          setToken(s.accessToken)
          setSession(s)
        }
      })
      .catch(() => undefined)
      .finally(() => setReady(true))
  }, [])

  const login = useCallback(async (email: string, password: string) => {
    const res = await api<AuthResponse>('/api/auth/login', { method: 'POST', body: JSON.stringify({ email, password }) })
    setToken(res.accessToken)
    await secureStorage.set(KEY, JSON.stringify(res))
    setSession(res)
  }, [])

  const logout = useCallback(async () => {
    setToken(null)
    await secureStorage.remove(KEY)
    setSession(null)
  }, [])

  const value = useMemo(() => ({ ready, user: session?.user ?? null, login, logout }), [ready, session, login, logout])
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

export function useAuth() {
  const ctx = useContext(AuthContext)
  if (!ctx) throw new Error('useAuth must be used inside AuthProvider')
  return ctx
}
