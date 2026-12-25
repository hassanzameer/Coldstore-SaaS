/// <reference types="node" />
import { describe, expect, it, jest } from '@jest/globals'
jest.mock('@react-native-async-storage/async-storage', () => require('@react-native-async-storage/async-storage/jest/async-storage-mock'))
import { readdirSync, readFileSync } from 'fs'
import { join } from 'path'
import { translator, ur } from './i18n'

describe('translator', () => {
  it('translates to Urdu with placeholders and falls back to English', () => {
    expect(translator('ur')('Save pass ({n} bags)', { n: '1,200' })).toBe('گیٹ پاس محفوظ کریں (1,200 بوریاں)')
    expect(translator('ur')('Untranslated')).toBe('Untranslated')
    expect(translator('en')('Save pass ({n} bags)', { n: 5 })).toBe('Save pass (5 bags)')
  })

  it('keeps English names in one piece and starts the sentence from the right', () => {
    const line = translator('ur')('{c} · {n} free', { c: 'C3', n: '10,200' })
    expect(line).toBe('\u200F\u2068C3\u2069 · 10,200 خالی')
  })

  it('has Urdu, with the same placeholders, for every text the screens use', () => {
    const src = join(__dirname, '..')
    const files = (readdirSync(src, { recursive: true }) as string[]).filter((f) => /\.tsx?$/.test(f) && !f.includes('.test.'))
    const used = files.flatMap((f) => [...readFileSync(join(src, f), 'utf8').matchAll(/\btr\('([^']+)'/g)].map((m) => m[1]))
    expect(used.length).toBeGreaterThan(50)
    expect(used.filter((k) => !(k in ur))).toEqual([])
    const slots = (s: string) => (s.match(/\{\w+\}/g) ?? []).sort().join()
    expect(Object.keys(ur).filter((k) => slots(k) !== slots(ur[k]))).toEqual([])
  })
})
