import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react'
import { I18nContext, translator, type Lang } from './useT'

const KEY = 'coldstore.lang'

function load(): Lang {
  try {
    return localStorage.getItem(KEY) === 'ur' ? 'ur' : 'en'
  } catch {
    return 'en'
  }
}

export function I18nProvider({ children }: { children: ReactNode }) {
  const [lang, setLangState] = useState<Lang>(load)

  useEffect(() => {
    document.documentElement.lang = lang
    document.documentElement.dir = lang === 'ur' ? 'rtl' : 'ltr'
  }, [lang])

  const setLang = useCallback((next: Lang) => {
    try {
      localStorage.setItem(KEY, next)
    } catch {
      /* private mode: keep the choice for this visit only */
    }
    setLangState(next)
  }, [])

  const value = useMemo(() => ({ lang, setLang, t: translator(lang) }), [lang, setLang])
  return <I18nContext.Provider value={value}>{children}</I18nContext.Provider>
}
