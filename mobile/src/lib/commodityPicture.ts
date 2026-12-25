import type { PictureName } from '../components/pictures'

/** Whole-word match, so "Pineapple" is not an apple and آلوبخارا (plum) is not آلو (potato). */
const crops: [PictureName, RegExp][] = [
  ['potato', /\b(potato(es)?|aloo|alu)\b|(^|[\s(،])آلو(?!\s*بخار)(?=$|[\s)،])/i],
  ['onion', /\b(onions?|p[iy]+az)\b|پیاز/i],
  ['apple', /\b(apples?|s[ae]i?b)\b|(^|[\s(،])سیب(?=$|[\s)،])/i],
  ['kinnow', /\b(kinn?ow?s?|oranges?|citrus|malta)\b|کینو|مالٹا|سنگترہ/i],
  ['carrot', /\b(carrots?|gajar)\b|گاجر/i],
  ['tomato', /\b(tomato(es)?|tamatar)\b|ٹماٹر/i],
]

/** The drawing for a commodity by its name, in English, Roman Urdu or Urdu; a plain sack for anything else. */
export function commodityPicture(...names: (string | null | undefined)[]): PictureName {
  const text = names.filter(Boolean).join(' ')
  return crops.find(([, pattern]) => pattern.test(text))?.[0] ?? 'sack'
}
