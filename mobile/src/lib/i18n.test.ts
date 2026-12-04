import { describe, expect, it, jest } from '@jest/globals'
jest.mock('@react-native-async-storage/async-storage', () => require('@react-native-async-storage/async-storage/jest/async-storage-mock'))
import { translator } from './i18n'

describe('translator', () => {
  it('translates to Urdu with placeholders and falls back to English', () => {
    expect(translator('ur')('Save pass ({n} bags)', { n: '1,200' })).toBe('گیٹ پاس محفوظ کریں (1,200 بوریاں)')
    expect(translator('ur')('Untranslated')).toBe('Untranslated')
    expect(translator('en')('Save pass ({n} bags)', { n: 5 })).toBe('Save pass (5 bags)')
  })
})
