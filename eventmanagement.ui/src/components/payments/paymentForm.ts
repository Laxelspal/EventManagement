import type { SelectOption } from '../ui'
import {
  PaymentMethodValues,
  SimulatedPaymentOutcomeValues,
  type PaymentMethod,
  type SimulatePaymentRequest,
  type SimulatedPaymentOutcome,
} from '../../types/api.types'

export interface PaymentFormValues {
  method: string
  outcome: string
  failureReason: string
}

export interface PaymentFormErrors {
  method?: string
  outcome?: string
  failureReason?: string
}

export const PAID_PAYMENT_METHOD_OPTIONS: SelectOption[] = [
  { value: String(PaymentMethodValues.Card), label: 'Credit / Debit Card' },
  { value: String(PaymentMethodValues.BankTransfer), label: 'Bank Transfer' },
  { value: String(PaymentMethodValues.Cash), label: 'Cash (At Venue)' },
]

export const SIMULATED_OUTCOME_OPTIONS: SelectOption[] = [
  {
    value: String(SimulatedPaymentOutcomeValues.Succeed),
    label: 'Simulate Success',
  },
  {
    value: String(SimulatedPaymentOutcomeValues.Fail),
    label: 'Simulate Failure',
  },
  {
    value: String(SimulatedPaymentOutcomeValues.Auto),
    label: 'Auto (Gateway Default)',
  },
]

export const INITIAL_PAYMENT_FORM_VALUES: PaymentFormValues = {
  method: String(PaymentMethodValues.Card),
  outcome: String(SimulatedPaymentOutcomeValues.Succeed),
  failureReason: '',
}

const VALID_PAID_METHODS = new Set<number>([
  PaymentMethodValues.Card,
  PaymentMethodValues.BankTransfer,
  PaymentMethodValues.Cash,
])

const VALID_OUTCOMES = new Set<number>([
  SimulatedPaymentOutcomeValues.Auto,
  SimulatedPaymentOutcomeValues.Succeed,
  SimulatedPaymentOutcomeValues.Fail,
])

export function validatePaymentForm(values: PaymentFormValues): PaymentFormErrors {
  const errors: PaymentFormErrors = {}
  const methodNum = Number(values.method)
  const outcomeNum = Number(values.outcome)

  if (!values.method || !VALID_PAID_METHODS.has(methodNum)) {
    errors.method = 'Please select a valid payment method.'
  }

  if (values.outcome === '' || !VALID_OUTCOMES.has(outcomeNum)) {
    errors.outcome = 'Please select a simulated payment outcome.'
  }

  if (values.failureReason.trim().length > 500) {
    errors.failureReason = 'Failure reason must be 500 characters or fewer.'
  }

  return errors
}

export function createIdempotencyKey(registrationId: string): string {
  const randomPart =
    typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function'
      ? crypto.randomUUID()
      : `${Date.now()}-${Math.random().toString(36).slice(2, 10)}`
  return `pay-${registrationId.slice(0, 8)}-${randomPart}`.slice(0, 100)
}

export function toSimulatePaymentRequest(
  registrationId: string,
  values: PaymentFormValues,
  idempotencyKey: string,
): SimulatePaymentRequest {
  const outcome = Number(values.outcome) as SimulatedPaymentOutcome
  const trimmedFailure = values.failureReason.trim()

  return {
    registrationId,
    method: Number(values.method) as PaymentMethod,
    outcome,
    failureReason:
      outcome === SimulatedPaymentOutcomeValues.Fail && trimmedFailure
        ? trimmedFailure
        : null,
    idempotencyKey,
  }
}
