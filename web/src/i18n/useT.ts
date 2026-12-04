import { createContext, useContext } from 'react'
import { ur } from './ur'

export type Lang = 'en' | 'ur'

/** Translates an English string. Untranslated strings fall back to English; `{name}` placeholders are filled from `vars`. */
export type Translate = (text: string, vars?: Record<string, string | number>) => string

export interface I18nState {
  lang: Lang
  setLang: (lang: Lang) => void
  t: Translate
}

const dictionaries: Record<Lang, Record<string, string>> = { en: {}, ur }

export function translator(lang: Lang): Translate {
  const dict = dictionaries[lang]
  return (text, vars) => {
    const s = dict[text] ?? text
    return vars ? s.replace(/\{(\w+)\}/g, (m, k: string) => (k in vars ? String(vars[k]) : m)) : s
  }
}

export const I18nContext = createContext<I18nState>({ lang: 'en', setLang: () => {}, t: translator('en') })

/** Works without a provider (English), so components render the same in tests. */
export const useT = () => useContext(I18nContext)
