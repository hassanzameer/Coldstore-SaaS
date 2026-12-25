import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { describe, expect, it } from 'vitest'
import type { PaymentMethod } from '../api/types'
import { PaymentMethodBadge, PaymentMethodSelect } from './PaymentMethod'

function Harness() {
  const [m, setM] = useState<PaymentMethod>('Cash')
  return <><PaymentMethodSelect value={m} onChange={setM} /><output>{m}</output></>
}

describe('payment method dropdown', () => {
  it('opens a list of every method and picks with the mouse', async () => {
    render(<Harness />)
    const button = screen.getByRole('button', { name: /Method/ })
    expect(button).toHaveTextContent('Cash')
    await userEvent.click(button)
    expect(screen.getAllByRole('option')).toHaveLength(5)
    await userEvent.click(screen.getByRole('option', { name: 'JazzCash' }))
    expect(screen.queryByRole('listbox')).not.toBeInTheDocument()
    expect(screen.getByText('JazzCash', { selector: 'output' })).toBeInTheDocument()
  })

  it('works from the keyboard like a select', async () => {
    render(<Harness />)
    const user = userEvent.setup()
    await user.tab()
    await user.keyboard('{ArrowDown}')
    expect(screen.getByRole('listbox')).toBeInTheDocument()
    await user.keyboard('{End}{Enter}')
    expect(screen.getByText('Easypaisa', { selector: 'output' })).toBeInTheDocument()
    await user.keyboard('{ArrowDown}c{Enter}')
    expect(screen.getByText('Cash', { selector: 'output' })).toBeInTheDocument()
    await user.keyboard('{ArrowDown}{Escape}')
    expect(screen.queryByRole('listbox')).not.toBeInTheDocument()
  })

  it('shows a method with its name', () => {
    render(<PaymentMethodBadge method="BankTransfer" />)
    expect(screen.getByText('Bank transfer')).toBeInTheDocument()
  })
})
