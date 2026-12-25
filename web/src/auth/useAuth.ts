import { createContext, useContext } from 'react'
import type { CurrentUser, PlatformRight } from '../api/types'

export interface AuthState {
  user: CurrentUser | null
  login: (email: string, password: string) => Promise<void>
  logout: () => void
  hasRole: (...roles: string[]) => boolean
  /** Whether a portal admin may make this kind of change. The API enforces it; this only hides buttons. */
  can: (right: PlatformRight) => boolean
}

export const AuthContext = createContext<AuthState | null>(null)

export function useAuth() {
  const ctx = useContext(AuthContext)
  if (!ctx) throw new Error('useAuth must be used inside AuthProvider')
  return ctx
}
