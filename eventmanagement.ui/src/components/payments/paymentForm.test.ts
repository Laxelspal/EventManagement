import { describe, expect, it } from 'vitest'
import {
  PaymentMethodValues,
  SimulatedPaymentOutcomeValues,
} from '../../types/api.types'
import {
  createIdempotencyKey,
  INITIAL_PAYMENT_FORM_VALUES,
  toSimulatePaymentRequest,
  validatePaymentForm,
} from './paymentForm'

describe('paymentForm', () => {
  it('accepts valid initial payment form values', () => {
    const errors = validatePaymentForm(INITIAL_PAYMENT_FORM_VALUES)
    expect(errors).toEqual({})
  })

  it('rejects empty or invalid payment methods for paid events', () => {
    expect(
      validatePaymentForm({
        ...INITIAL_PAYMENT_FORM_VALUES,
        method: '',
      }).method,
    ).toBeDefined()

    expect(
      validatePaymentForm({
        ...INITIAL_PAYMENT_FORM_VALUES,
        method: String(PaymentMethodValues.Free),
      }).method,
    ).toBeDefined()
  })

  it('rejects failure reason longer than 500 characters', () => {
    const errors = validatePaymentForm({
      ...INITIAL_PAYMENT_FORM_VALUES,
      outcome: String(SimulatedPaymentOutcomeValues.Fail),
      failureReason: 'x'.repeat(501),
    })
    expect(errors.failureReason).toBeDefined()
  })

  it('maps SimulatePaymentRequest and omits failureReason unless outcome is Fail', () => {
    const key = createIdempotencyKey('11111111-2222-3333-4444-555555555555')
    expect(key.length).toBeLessThanOrEqual(100)

    const successReq = toSimulatePaymentRequest(
      '11111111-2222-3333-4444-555555555555',
      {
        method: String(PaymentMethodValues.BankTransfer),
        outcome: String(SimulatedPaymentOutcomeValues.Succeed),
        failureReason: 'ignored reason',
      },
      key,
    )
    expect(successReq).toEqual({
      registrationId: '11111111-2222-3333-4444-555555555555',
      method: PaymentMethodValues.BankTransfer,
      outcome: SimulatedPaymentOutcomeValues.Succeed,
      failureReason: null,
      idempotencyKey: key,
    })

    const failReq = toSimulatePaymentRequest(
      '11111111-2222-3333-4444-555555555555',
      {
        method: String(PaymentMethodValues.Card),
        outcome: String(SimulatedPaymentOutcomeValues.Fail),
        failureReason: '  Card declined  ',
      },
      key,
    )
    expect(failReq.failureReason).toBe('Card declined')
  })
})
