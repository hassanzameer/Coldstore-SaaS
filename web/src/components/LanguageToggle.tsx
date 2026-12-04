import { useT } from '../i18n/useT'

/** Switches between English and Urdu. Each option is labelled in its own language so either reader can find it. */
export function LanguageToggle() {
  const { lang, setLang } = useT()
  return (
    <div className="lang" role="group" aria-label="Language / زبان">
      <button type="button" lang="en" aria-pressed={lang === 'en'} onClick={() => setLang('en')}>English</button>
      <button type="button" lang="ur" aria-pressed={lang === 'ur'} onClick={() => setLang('ur')}>اردو</button>
    </div>
  )
}
