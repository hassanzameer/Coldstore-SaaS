/// <reference types="node" />
import { describe, expect, it } from '@jest/globals'
import { readdirSync, readFileSync } from 'fs'
import { join } from 'path'
import { pictures } from '../components/pictures'
import { commodityPicture } from './commodityPicture'

describe('commodityPicture', () => {
  it.each([
    ['Potato (Seed)', 'potato'], ['Aloo', 'potato'], ['آلو', 'potato'], ['Onion', 'onion'], ['پیاز', 'onion'], ['Red Apples', 'apple'], ['سیب', 'apple'],
    ['Kinnow', 'kinnow'], ['مالٹا', 'kinnow'], ['Carrot', 'carrot'], ['Tomatoes', 'tomato'], ['Rice', 'sack'], ['Pineapple', 'sack'], ['آلو بخارا', 'sack'], ['آلوبخارا', 'sack'],
  ])('%s is drawn as %s', (name, picture) => expect(commodityPicture(name)).toBe(picture))

  it('uses the Urdu name when the English one says nothing', () => expect(commodityPicture('Lady Rosetta', 'آلو')).toBe('potato'))
})

it('has the same drawings as the web app (run `npm run pictures` if this fails)', () => {
  const dir = join(__dirname, '../../../web/public/pictures')
  const web = Object.fromEntries(readdirSync(dir).map((f) => [f.replace('.svg', ''), readFileSync(join(dir, f), 'utf8').replace(/\n/g, '')]))
  expect(pictures).toEqual(web)
})

it('picks crops by the same words as the web app', () => {
  const rules = (file: string) => readFileSync(file, 'utf8').split('\n').slice(1).join('\n')
  expect(rules(join(__dirname, 'commodityPicture.ts'))).toBe(rules(join(__dirname, '../../../web/src/lib/commodityPicture.ts')))
})
