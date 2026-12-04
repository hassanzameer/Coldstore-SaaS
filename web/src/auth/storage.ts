import type { AuthResponse } from '../api/types'

const KEY = 'coldstore.session'

// Storage can be unavailable (private mode, blocked site data); the app still works for the tab's lifetime.
export function loadSession(): AuthResponse | null {
  try {
    const raw = localStorage.getItem(KEY)
    if (!raw) return null
    const session = JSON.parse(raw) as AuthResponse
    return new Date(session.expiresAt) > new Date() ? session : null
  } catch {
    return null
  }
}

export function saveSession(session: AuthResponse | null) {
  try {
    if (session) localStorage.setItem(KEY, JSON.stringify(session))
    else localStorage.removeItem(KEY)
  } catch {
    /* ignore */
  }
}
