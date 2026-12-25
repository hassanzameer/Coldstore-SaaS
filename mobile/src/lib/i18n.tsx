import AsyncStorage from '@react-native-async-storage/async-storage'
import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react'
import { I18nManager, Platform } from 'react-native'

import { applyDirection } from './direction'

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
  Occupancy: 'بھری ہوئی جگہ',
  'Bags in store': 'اسٹور میں بوریاں',
  'Free space (bags)': 'خالی جگہ (بوریاں)',
  'Showing saved data; pull to refresh when online.': 'محفوظ شدہ معلومات دکھائی جا رہی ہیں؛ آن لائن ہونے پر تازہ کرنے کے لیے نیچے کھینچیں۔',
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
  'Offline: balances are from the last sync.': 'آف لائن: بوریوں کی تعداد آخری بار ملنے والی معلومات کے مطابق ہے۔',
  'No bags in store for this customer here.': 'یہاں اس گاہک کی کوئی بوری موجود نہیں۔',
  'Search name, code, village or phone': 'نام، کوڈ، گاؤں یا فون تلاش کریں',
  'Offline: showing saved list.': 'آف لائن: محفوظ شدہ فہرست دکھائی جا رہی ہے۔',
  'No customers found.': 'کوئی گاہک نہیں ملا۔',
  'Offline: entries are saved on this phone': 'آف لائن: اندراجات اس فون پر محفوظ ہیں',
  // Sync states (needs native-speaker review)
  'Saved on this phone': 'اس فون پر محفوظ ہو گیا',
  'Sending now. It is posted only when it gets its number; check Sync.': 'بھیجا جا رہا ہے۔ نمبر ملنے پر ہی درج ہوگا؛ "اندراجات کی حالت" دیکھیں۔',
  'No signal. It will be sent when the phone is back online; check Sync.': 'سگنل نہیں ہے۔ انٹرنیٹ آنے پر بھیج دیا جائے گا؛ "اندراجات کی حالت" دیکھیں۔',
  '{n} saved on this phone, waiting to sync': 'اس فون پر محفوظ: {n}، بھیجنا باقی ہے',
  'Sign in again to send them': 'بھیجنے کے لیے دوبارہ لاگ اِن کریں',
  '{n} not accepted, tap to review': 'قبول نہیں ہوئے: {n}، دیکھنے کے لیے دبائیں',
  Sync: 'اندراجات کی حالت',
  Synced: 'بھیج دیا گیا',
  'Waiting to sync': 'بھیجنا باقی',
  'Not accepted': 'قبول نہیں ہوا',
  'Send now': 'ابھی بھیجیں',
  'Send again': 'دوبارہ بھیجیں',
  Online: 'آن لائن',
  'Sending…': 'بھیجا جا رہا ہے…',
  'Nothing entered on this phone yet.': 'اس فون پر ابھی کوئی اندراج نہیں ہوا۔',
  'Keep for now': 'ابھی رہنے دیں',
  'Your session has ended. Sign in again; waiting entries are kept and will be sent.': 'آپ کا لاگ اِن ختم ہو گیا ہے۔ دوبارہ لاگ اِن کریں؛ باقی اندراجات محفوظ ہیں اور بھیج دیے جائیں گے۔',
  'Fix the problem (for example dues or stock), then send again, or discard this entry and enter it fresh.': 'پہلے مسئلہ حل کریں (مثلاً بقایا یا اسٹاک)، پھر دوبارہ بھیجیں، یا یہ اندراج ختم کر کے نیا اندراج کریں۔',
  'Entered {t}': 'اندراج: {t}',
  'Synced {t}': 'بھیجا گیا: {t}',
  's/o {name}': 'ولد {name}',
  '{c} · {n} free': '{c} · {n} خالی',
  '{c} · {n} can go out': '{c} · {n} نکل سکتی ہیں',
  '{n} reserved': '{n} مخصوص',
  'Inward · {name} · {n} bags → {c}': 'آمد · {name} · {n} بوریاں ← {c}',
  'Outward · {name} · {n} bags': 'روانگی · {name} · {n} بوریاں',
  'Entry not accepted': 'اندراج قبول نہیں ہوا',
  'The server rejected this entry.': 'سرور نے یہ اندراج قبول نہیں کیا۔',
  '(+{n} more)': '(مزید {n})',
  'Review later': 'بعد میں دیکھیں',
  'Network request failed': 'انٹرنیٹ سے رابطہ نہیں ہو سکا۔',
  'Could not load occupancy': 'بھری ہوئی جگہ کی معلومات نہیں مل سکیں۔',
  'Could not load setup data': 'ضروری معلومات نہیں مل سکیں۔',
  'Could not load facilities': 'مقامات کی فہرست نہیں مل سکی۔',
  'Could not load customers': 'گاہکوں کی فہرست نہیں مل سکی۔',
  'No saved stock for this customer. Connect once to load their lots.': 'اس گاہک کا اسٹاک فون پر محفوظ نہیں۔ لاٹیں دیکھنے کے لیے ایک بار انٹرنیٹ سے جڑیں۔',
  OK: 'ٹھیک ہے',
  Discard: 'ختم کریں',
  'Sign in again': 'دوبارہ لاگ اِن کریں',
  'Owes Rs {amount}. The pass will be refused until it is paid or an Owner/Admin releases it from the web app.': 'ان کے ذمے {amount} روپے بقایا ہیں۔ جب تک ادائیگی نہ ہو یا مالک یا ایڈمن ویب ایپ سے اجازت نہ دے، گیٹ پاس قبول نہیں ہوگا۔',
  'Collect Rs {amount} before these bags go out.': 'یہ بوریاں نکلنے سے پہلے {amount} روپے وصول کریں۔',
  'Season rent on these bags: Rs {amount}': 'ان بوریوں کا سیزن کرایہ: {amount} روپے',
  'Earlier dues and rent: Rs {amount}': 'پچھلا بقایا اور کرایہ: {amount} روپے',
  'Record the payment in the office first, or ask an Owner/Admin to release it from the web app.': 'پہلے دفتر میں ادائیگی درج کروائیں، یا مالک یا ایڈمن سے ویب ایپ پر اجازت لیں۔',
  'Season rent on these bags (Rs {amount}) is covered by payments already made.': 'ان بوریوں کا سیزن کرایہ ({amount} روپے) پہلے کی ادائیگی سے پورا ہے۔',
  'No signal: dues and season rent are checked when this pass syncs.': 'سگنل نہیں ہے: بقایا اور سیزن کا کرایہ گیٹ پاس بھیجتے وقت چیک ہوں گے۔',
}

const RLM = '\u200F'
/** Keeps an English name, code or date in one piece inside an Urdu sentence (Unicode first-strong isolate). */
const isolate = (v: string) => (/[A-Za-z]/.test(v) ? `\u2068${v}\u2069` : v)

export function translator(lang: Lang): Translate {
  const dict = lang === 'ur' ? ur : {}
  return (text, vars) => {
    const urdu = dict[text]
    const s = urdu ?? text
    if (!vars) return s
    const filled = s.replace(/\{(\w+)\}/g, (m, k: string) => (k in vars ? (urdu ? isolate(String(vars[k])) : String(vars[k])) : m))
    // A sentence that opens with an English name or code would otherwise be laid out left-to-right.
    return urdu && s.startsWith('{') ? RLM + filled : filled
  }
}

interface I18nState {
  lang: Lang
  setLang: (lang: Lang) => void
  tr: Translate
}

const I18nContext = createContext<I18nState>({ lang: 'en', setLang: () => {}, tr: translator('en') })
const KEY = 'coldstore.lang'

/** Language choice, remembered on the phone. Urdu runs the whole app right-to-left (see applyDirection). */
export function I18nProvider({ children }: { children: ReactNode }) {
  const [lang, setLangState] = useState<Lang>(() => (Platform.OS !== 'web' && I18nManager.getConstants().isRTL ? 'ur' : 'en'))
  useEffect(() => {
    AsyncStorage.getItem(KEY)
      .then((v) => {
        const saved: Lang = v === 'ur' ? 'ur' : 'en'
        setLangState(saved)
        return applyDirection(saved === 'ur')
      })
      .catch(() => {})
  }, [])
  const setLang = useCallback((next: Lang) => {
    setLangState(next)
    // Save first: changing direction reloads the app, which then starts in the saved language.
    AsyncStorage.setItem(KEY, next).then(() => applyDirection(next === 'ur')).catch(() => {})
  }, [])
  const value = useMemo(() => ({ lang, setLang, tr: translator(lang) }), [lang, setLang])
  return <I18nContext.Provider value={value}>{children}</I18nContext.Provider>
}

export const useI18n = () => useContext(I18nContext)
