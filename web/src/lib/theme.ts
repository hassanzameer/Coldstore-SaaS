import { useCallback, useState } from 'react'

/**
 * Light is the default for everyone. Dark is only used when the person picks it in their user menu; the operating
 * system's dark setting does not change the app. The choice is remembered on this device.
 */
export type Theme = 'light' | 'dark'
const KEY = 'coldstore.theme'

export function storedTheme(): Theme {
  try {
    return localStorage.getItem(KEY) === 'dark' ? 'dark' : 'light'
  } catch {
    return 'light'
  }
}

export function applyTheme(theme: Theme) {
  document.documentElement.dataset.theme = theme
}

export function useTheme() {
  const [theme, setState] = useState<Theme>(storedTheme)
  const setTheme = useCallback((next: Theme) => {
    try { localStorage.setItem(KEY, next) } catch { /* keep for this visit */ }
    applyTheme(next)
    setState(next)
  }, [])
  return { theme, setTheme }
}
