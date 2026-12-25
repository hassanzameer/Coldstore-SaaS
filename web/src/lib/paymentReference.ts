import type { PaymentMethod } from '../api/types'

/**
 * What the reference field asks for, by payment method: the cheque number for a cheque, the transaction ID for a bank
 * transfer or mobile wallet. Cash has no reference, so the field is hidden, unless the form keeps a slip number for cash.
 */
export function referenceField(method: PaymentMethod, opts: { cashSlip?: boolean } = {}): { label: string; placeholder: string } | null {
  switch (method) {
    case 'Cheque': return { label: 'Cheque no.', placeholder: 'e.g. 00451234' }
    case 'BankTransfer': return { label: 'Bank transaction ID', placeholder: 'From the bank slip or app' }
    case 'JazzCash': return { label: 'JazzCash transaction ID', placeholder: 'TID from the SMS' }
    case 'Easypaisa': return { label: 'Easypaisa transaction ID', placeholder: 'TID from the SMS' }
    case 'Cash': return opts.cashSlip ? { label: 'Receipt slip no. (optional)', placeholder: 'If you wrote a paper slip' } : null
  }
}
