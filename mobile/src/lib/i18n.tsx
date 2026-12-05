import AsyncStorage from '@react-native-async-storage/async-storage'
import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react'

export type Lang = 'en' | 'ur'
export type Translate = (text: string, vars?: Record<string, string | number>) => string

/** Urdu strings keyed by the English text; anything missing stays in English. Kept in step with the web dictionary. */
export const ur: Record<string, string> = {
  'Sign in': 'لاگ اِن',
  'Sign out': 'لاگ آؤٹ',
  Email: 'ای میل',
  Password: 'پاس ورڈ',
  'Cannot reach the server. Check your internet connection.': 'سرور سے رابطہ نہیں ہو سکا۔ اپنا انٹرنیٹ چیک کریں۔',
  'New inward': 'نئی آمد',
  'New outward': 'نئی روانگی',
  Customers: 'گاہک',
  Occupancy: 'بھراؤ',
  'Showing saved data; pull to refresh when online.': 'محفوظ شدہ معلومات دکھائی جا رہی ہیں؛ آن لائن ہو کر نیچے کھینچیں۔',
  '{a} of {b} bags': '{b} میں سے {a} بوریاں',
  'New inward pass': 'نیا آمد گیٹ پاس',
  'New outward pass': 'نیا روانگی گیٹ پاس',
  Facility: 'مقام',
  Commodity: 'جنس',
  Customer: 'گاہک',
  Change: 'تبدیل کریں',
  'Type name, code or village': 'نام، کوڈ یا گاؤں لکھیں',
  Chamber: 'چیمبر',
  Bags: 'بوریاں',
  'Bags out': 'جانے والی بوریاں',
  'Only about {n} bags free in {c}.': '{c} میں تقریباً {n} بوریوں کی جگہ خالی ہے۔',
  'Only {n} available': 'صرف {n} موجود ہیں',
  'Vehicle number': 'گاڑی نمبر',
  'Bag mark': 'مارکہ',
  'Collected by': 'وصول کنندہ',
  'Farmer, buyer or agent': 'کاشتکار، خریدار یا ایجنٹ',
  All: 'سب',
  'Save pass': 'گیٹ پاس محفوظ کریں',
  'Save pass ({n} bags)': 'گیٹ پاس محفوظ کریں ({n} بوریاں)',
  Saved: 'محفوظ ہو گیا',
  'Saved offline': 'فون پر محفوظ ہو گیا',
  'The pass is being posted.': 'گیٹ پاس پوسٹ ہو رہا ہے۔',
  'It will be posted when the phone is back online.': 'فون آن لائن ہوتے ہی پوسٹ ہو جائے گا۔',
  'Offline: balances are from the last sync.': 'آف لائن: بیلنس آخری سنک کے مطابق ہیں۔',
  'No bags in store for this customer here.': 'یہاں اس گاہک کی کوئی بوری موجود نہیں۔',
  'Search name, code, village or phone': 'نام، کوڈ، گاؤں یا فون تلاش کریں',
  'Offline: showing saved list.': 'آف لائن: محفوظ شدہ فہرست۔',
  'No customers found.': 'کوئی گاہک نہیں ملا۔',
  'Offline: entries are saved on this phone': 'آف لائن: اندراجات اس فون پر محفوظ ہیں',
  // Sync states (needs native-speaker review)
  'Saved on this phone': 'فون پر محفوظ',
  'Sending now. It is posted only when it gets its number; check Sync.': 'بھیجا جا رہا ہے۔ نمبر ملنے پر ہی درج ہوگا؛ سنک دیکھیں۔',
  'No signal. It will be sent when the phone is back online; check Sync.': 'سگنل نہیں۔ انٹرنیٹ آنے پر بھیج دیا جائے گا؛ سنک دیکھیں۔',
  '{n} saved on this phone, waiting to sync': '{n} فون پر محفوظ، بھیجنا باقی',
  'Sign in again to send them': 'بھیجنے کے لیے دوبارہ لاگ اِن کریں',
  '{n} not accepted, tap to review': '{n} قبول نہیں ہوئے، دیکھنے کے لیے دبائیں',
  Sync: 'سنک',
  Synced: 'بھیج دیا گیا',
  'Waiting to sync': 'بھیجنا باقی',
  'Not accepted': 'قبول نہیں ہوا',
  'Send now': 'ابھی بھیجیں',
  'Send again': 'دوبارہ بھیجیں',
  Discard: 'ختم کریں',
  'Sign in again': 'دوبارہ لاگ اِن',
  'Owes Rs {amount}. The pass will be refused until it is paid or an Owner/Admin releases it from the web app.': 'بقایا {amount} روپے۔ ادائیگی یا مالک/ایڈمن کی ویب سے اجازت کے بغیر پاس مسترد ہو گا۔',
  'Collect Rs {amount} before these bags go out.': 'یہ بوریاں نکلنے سے پہلے {amount} روپے وصول کریں۔',
  'Season rent on these bags: Rs {amount}': 'ان بوریوں کا سیزن کرایہ: {amount} روپے',
  'Earlier dues and rent: Rs {amount}': 'پچھلا بقایا اور کرایہ: {amount} روپے',
  'Record the payment in the office first, or ask an Owner/Admin to release it from the web app.': 'پہلے دفتر میں ادائیگی درج کروائیں، یا مالک/ایڈمن سے ویب پر اجازت لیں۔',
  'Season rent on these bags (Rs {amount}) is covered by payments already made.': 'ان بوریوں کا سیزن کرایہ ({amount} روپے) پہلے کی ادائیگی سے پورا ہے۔',
  'No signal: dues and season rent are checked when this pass syncs.': 'سگنل نہیں: بقایا اور سیزن کرایہ پاس بھیجنے پر چیک ہوں گے۔',
}

export function translator(lang: Lang): Translate {
  const dict = lang === 'ur' ? ur : {}
  return (text, vars) => {
    const s = dict[text] ?? text
    return vars ? s.replace(/\{(\w+)\}/g, (m, k: string) => (k in vars ? String(vars[k]) : m)) : s
  }
}

interface I18nState {
  lang: Lang
  setLang: (lang: Lang) => void
  tr: Translate
}

const I18nContext = createContext<I18nState>({ lang: 'en', setLang: () => {}, tr: translator('en') })
const KEY = 'coldstore.lang'

/** Language choice, remembered on the phone. Layout stays left-to-right; Urdu text is right-aligned where it is shown. */
export function I18nProvider({ children }: { children: ReactNode }) {
  const [lang, setLangState] = useState<Lang>('en')
  useEffect(() => {
    AsyncStorage.getItem(KEY).then((v) => v === 'ur' && setLangState('ur')).catch(() => {})
  }, [])
  const setLang = useCallback((next: Lang) => {
    setLangState(next)
    AsyncStorage.setItem(KEY, next).catch(() => {})
  }, [])
  const value = useMemo(() => ({ lang, setLang, tr: translator(lang) }), [lang, setLang])
  return <I18nContext.Provider value={value}>{children}</I18nContext.Provider>
}

export const useI18n = () => useContext(I18nContext)
