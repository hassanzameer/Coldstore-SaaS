import type { CustomerAdvance, CustomerPayment, InwardPass, OutwardPass, OwnershipTransfer, PaymentMethod } from '../api/types'
import { maskCnic, rupees } from './format'

export type SlipKind = 'inward' | 'outward' | 'transfer' | 'receipt' | 'advance'
export type SlipDoc = InwardPass | OutwardPass | OwnershipTransfer | CustomerPayment | CustomerAdvance

export const titles: Record<SlipKind, [string, string]> = {
  inward: ['Inward gate pass', 'آمد گیٹ پاس'],
  outward: ['Outward gate pass', 'روانگی گیٹ پاس'],
  transfer: ['In-store sale slip', 'اسٹور کے اندر فروخت کی پرچی'],
  receipt: ['Payment receipt', 'وصولی کی رسید'],
  advance: ['Advance voucher', 'پیشگی رقم کی رسید'],
}

const methods: Record<PaymentMethod, string> = {
  Cash: 'Cash · نقد', BankTransfer: 'Bank transfer · بینک', Cheque: 'Cheque · چیک', JazzCash: 'JazzCash', Easypaisa: 'Easypaisa',
}

export interface Slip {
  /** Overrides the kind's title, e.g. a store purchase. */
  title?: [string, string]
  number: string
  at: string
  dateOnly?: boolean
  cancelled: boolean
  facility?: string
  parties: [string, string, string][]
  fields: [string, string, string | null][]
  lines?: { lot: string; chamber: string; bags: number }[]
  total?: number
  amount?: number
  note?: string
  signs: string[]
}

export function toSlip(kind: SlipKind, d: SlipDoc): Slip {
  if (kind === 'inward') {
    const p = d as InwardPass
    return {
      number: p.number, at: p.receivedAt, cancelled: p.status === 'Cancelled', facility: p.facilityName,
      parties: [['Customer', 'گاہک', `${p.customerName} (${p.customerCode})`]],
      fields: [['Commodity', 'جنس', p.commodityName], ['Season', 'سیزن', p.seasonName], ['Lot no.', 'لاٹ نمبر', p.number],
        ['Bag mark', 'مارکہ', p.bagMark], ['Vehicle', 'گاڑی نمبر', p.vehicleNumber], ['Remarks', 'تفصیل', p.remarks]],
      lines: p.lines.map((l) => ({ lot: p.number, chamber: l.chamberCode, bags: l.bags })), total: p.totalBags,
      note: 'Keep this pass. Quote the lot number to take bags out.',
      signs: ['Munshi · منشی', 'Customer / driver · گاہک / ڈرائیور'],
    }
  }
  if (kind === 'outward') {
    const p = d as OutwardPass
    return {
      number: p.number, at: p.dispatchedAt, cancelled: p.status === 'Cancelled', facility: p.facilityName,
      parties: [['Owner of the bags', 'بوریوں کا مالک', `${p.customerName} (${p.customerCode})`]],
      fields: [['Collected by', 'وصول کنندہ', p.collectedBy], ['CNIC', 'شناختی کارڈ', maskCnic(p.collectorCnic)], ['Vehicle', 'گاڑی نمبر', p.vehicleNumber],
        ['Truck load', 'ٹرک لوڈ', p.truckLoadNumber ?? null], ['Remarks', 'تفصیل', p.remarks],
        ['Season rent on these bags', 'ان بوریوں کا سیزن کرایہ', p.seasonRentAtIssue ? rupees(p.seasonRentAtIssue) : null],
        ['Dues override', 'بقایا کے باوجود اجازت', p.duesOverridden ? `${rupees(p.duesAtIssue)}: ${p.duesOverrideReason ?? ''}` : null]],
      lines: p.lines.map((l) => ({ lot: l.lotNumber, chamber: l.chamberCode, bags: l.bags })), total: p.totalBags,
      signs: ['Munshi · منشی', 'Customer / driver · گاہک / ڈرائیور'],
    }
  }
  if (kind === 'receipt') {
    const p = d as CustomerPayment
    return {
      number: p.number, at: p.receivedOn, dateOnly: true, cancelled: p.status === 'Void',
      parties: [['Received from', 'کس سے وصول ہوا', `${p.customerName} (${p.customerCode})`]],
      fields: [['Method', 'طریقہ', methods[p.method] ?? p.method], ['Reference', 'حوالہ', p.reference], ['Notes', 'تفصیل', p.notes]],
      amount: p.amount, note: 'Credited to the customer\'s account.',
      signs: ['Received by · وصول کنندہ', 'Customer · گاہک'],
    }
  }
  if (kind === 'advance') {
    const a = d as CustomerAdvance
    return {
      number: a.number, at: a.givenOn, dateOnly: true, cancelled: a.status === 'Void',
      parties: [['Given to', 'کس کو دیا', `${a.customerName} (${a.customerCode})`]],
      fields: [['Method', 'طریقہ', methods[a.method] ?? a.method], ['Notes', 'تفصیل', a.notes]],
      amount: a.amount, note: 'Lent against stored stock. Owed to the store and charged to the customer\'s account.',
      signs: ['Paid by · ادا کنندہ', 'Received by customer · وصول کنندہ'],
    }
  }
  const x = d as OwnershipTransfer
  const base: Slip = {
    number: x.number, at: x.transferredAt, cancelled: x.status === 'Cancelled', facility: x.facilityName,
    parties: [['Seller', 'فروخت کنندہ', `${x.fromCustomerName} (${x.fromCustomerCode})`], ['Buyer', 'خریدار', `${x.toCustomerName} (${x.toCustomerCode})`]],
    fields: [],
    lines: x.lines.map((l) => ({ lot: `${l.fromLotNumber} → ${l.toLotNumber}`, chamber: l.chamberCode, bags: l.bags })), total: x.totalBags,
    signs: ['Munshi · منشی', 'Seller · فروخت کنندہ', 'Buyer · خریدار'],
  }
  if (x.isStorePurchase) {
    const price = x.agreedPrice ?? 0
    const cash = x.cashPaidOut ?? 0
    return {
      ...base,
      title: ['Store purchase slip', 'اسٹور خریداری کی پرچی'],
      parties: [['Seller', 'فروخت کنندہ', `${x.fromCustomerName} (${x.fromCustomerCode})`], ['Bought by', 'خریدار', 'The cold store · کولڈ اسٹور']],
      fields: [['Price', 'قیمت', rupees(price)], ['Set against dues', 'بقایا میں سے کاٹے گئے', rupees(price - cash)],
        ['Paid in cash', 'نقد ادائیگی', rupees(cash)],
        ['Includes season rent on these bags', 'اس میں ان بوریوں کا سیزن کرایہ', x.seasonRentAtIssue ? rupees(x.seasonRentAtIssue) : null], ['Remarks', 'تفصیل', x.remarks]],
      note: 'The price was credited to the seller\'s account and cleared what they owed first; the rest was paid in cash.',
      signs: ['Munshi · منشی', 'Seller · فروخت کنندہ', 'Owner · اسٹور کا مالک'],
    }
  }
  return {
    ...base,
    fields: [['Season rent paid by', 'سیزن کا کرایہ کون دے گا', x.rentPaidBy === 'Buyer' ? 'Buyer, when bags go out' : 'Seller'],
      ['Agreed price', 'طے شدہ قیمت', x.agreedPrice != null ? rupees(x.agreedPrice) : null], ['Remarks', 'تفصیل', x.remarks],
      ['Season rent on these bags', 'ان بوریوں کا سیزن کرایہ', x.seasonRentAtIssue ? rupees(x.seasonRentAtIssue) : null]],
    note: 'Bags stay in the same chamber. The buyer quotes the new lot number to take them out.',
  }
}

