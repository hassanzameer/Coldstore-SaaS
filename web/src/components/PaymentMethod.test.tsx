import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { describe, expect, it } from 'vitest'
import type { PaymentMethod } from '../api/types'
import { PaymentMethodBadge, PaymentMethodPicker } from './PaymentMethod'

function Harness() {
  const [m, setM] = useState<PaymentMethod>('Cash')
  return <><PaymentMethodPicker value={m} onChange={setM} /><output>{m}</output></>
}

describe('payment method picker', () => {
  it('is a radio group of every method and reports the choice', async () => {
    render(<Harness />)
    expect(screen.getAllByRole('radio')).toHaveLength(5)
    expect(screen.getByRole('radio', { name: 'Cash' })).toBeChecked()
    await userEvent.click(screen.getByRole('radio', { name: 'JazzCash' }))
    expect(screen.getByText('JazzCash', { selector: 'output' })).toBeInTheDocument()
    expect(screen.getByRole('radio', { name: 'JazzCash' })).toBeChecked()
  })

  it('shows a method with its name', () => {
    render(<PaymentMethodBadge method="BankTransfer" />)
    expect(screen.getByText('Bank transfer')).toBeInTheDocument()
  })
})
