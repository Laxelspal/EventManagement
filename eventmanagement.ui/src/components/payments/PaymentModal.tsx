import { useCallback, useRef, useState, type FormEvent } from 'react'
import { useApiRequest } from '../../hooks/useApiRequest'
import { useToast } from '../../hooks/useToast'
import { paymentsService } from '../../services/payments.service'
import {
  PaymentStatusValues,
  SimulatedPaymentOutcomeValues,
  type PaymentItem,
  type SimulatePaymentRequest,
} from '../../types/api.types'
import { Alert, Modal, SelectField, TextareaField } from '../ui'
import {
  createIdempotencyKey,
  INITIAL_PAYMENT_FORM_VALUES,
  PAID_PAYMENT_METHOD_OPTIONS,
  SIMULATED_OUTCOME_OPTIONS,
  toSimulatePaymentRequest,
  validatePaymentForm,
  type PaymentFormErrors,
  type PaymentFormValues,
} from './paymentForm'

export interface PayableRegistrationSummary {
  registrationId: string
  eventTitle: string
  ticketCode: string
  amount: number
  currency: string
}

interface PaymentModalProps {
  open: boolean
  registration: PayableRegistrationSummary | null
  onClose: () => void
  onPaymentSucceeded: (payment: PaymentItem) => void
  onPaymentFailed?: (payment: PaymentItem) => void
}

function formatAmount(amount: number, currency: string): string {
  return `${currency || 'USD'} ${Number(amount).toFixed(2)}`
}

export function PaymentModal({
  open,
  registration,
  onClose,
  onPaymentSucceeded,
  onPaymentFailed,
}: PaymentModalProps) {
  const { showToast } = useToast()

  const [values, setValues] = useState<PaymentFormValues>(INITIAL_PAYMENT_FORM_VALUES)
  const [errors, setErrors] = useState<PaymentFormErrors>({})
  const [failedPaymentMessage, setFailedPaymentMessage] = useState<string | null>(null)
  const idempotencyRef = useRef<{ registrationId: string; key: string } | null>(null)

  const {
    loading: processing,
    error: apiError,
    execute: submitPayment,
    reset: resetApiError,
  } = useApiRequest<PaymentItem, [SimulatePaymentRequest]>((signal, payload) =>
    paymentsService.simulate(payload, signal),
  )

  const resetForm = useCallback(() => {
    setValues(INITIAL_PAYMENT_FORM_VALUES)
    setErrors({})
    setFailedPaymentMessage(null)
    idempotencyRef.current = null
    resetApiError()
  }, [resetApiError])

  const handleClose = useCallback(() => {
    if (processing) return
    resetForm()
    onClose()
  }, [processing, resetForm, onClose])

  const handleFieldChange = <K extends keyof PaymentFormValues>(
    field: K,
    value: PaymentFormValues[K],
  ) => {
    setValues((prev) => ({ ...prev, [field]: value }))
    if (errors[field]) {
      setErrors((prev) => ({ ...prev, [field]: undefined }))
    }
    if (apiError) resetApiError()
    if (failedPaymentMessage) setFailedPaymentMessage(null)
  }

  const getOrCreateIdempotencyKey = (registrationId: string): string => {
    if (
      !idempotencyRef.current ||
      idempotencyRef.current.registrationId !== registrationId
    ) {
      idempotencyRef.current = {
        registrationId,
        key: createIdempotencyKey(registrationId),
      }
    }
    return idempotencyRef.current.key
  }

  const handleSubmit = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault()
    if (!registration || processing) return

    const validationErrors = validatePaymentForm(values)
    if (Object.keys(validationErrors).length > 0) {
      setErrors(validationErrors)
      return
    }

    setFailedPaymentMessage(null)
    const activeKey = getOrCreateIdempotencyKey(registration.registrationId)

    const payment = await submitPayment(
      toSimulatePaymentRequest(registration.registrationId, values, activeKey),
    )

    if (!payment) return

    if (payment.status === PaymentStatusValues.Succeeded) {
      showToast(
        `Payment confirmed! Ticket ${payment.ticketCode} is now active.`,
        'success',
      )
      resetForm()
      onPaymentSucceeded(payment)
      return
    }

    // Rotate idempotency key after a failed gateway attempt so retries execute cleanly
    idempotencyRef.current = {
      registrationId: registration.registrationId,
      key: createIdempotencyKey(registration.registrationId),
    }
    setFailedPaymentMessage(
      payment.failureReason ||
        'Payment failed. Your registration seat is still reserved — you can retry now or pay later.',
    )
    onPaymentFailed?.(payment)
  }

  const isSimulatingFailure =
    Number(values.outcome) === SimulatedPaymentOutcomeValues.Fail

  return (
    <Modal
      open={open && Boolean(registration)}
      title="Complete Event Payment"
      onClose={handleClose}
      cancelLabel="Pay Later"
      submitFormId="simulate-payment-form"
      submitLabel={failedPaymentMessage ? 'Retry Payment' : 'Confirm Payment'}
      submitLoading={processing}
      submitLoadingText="Processing payment..."
    >
      {registration && (
        <form
          id="simulate-payment-form"
          onSubmit={handleSubmit}
          noValidate
          className="space-y-4"
        >
          <div className="rounded-lg border border-slate-200 bg-slate-50 p-3.5 text-sm">
            <div className="font-semibold text-slate-900">
              {registration.eventTitle}
            </div>
            <div className="mt-1 flex items-center justify-between text-xs text-slate-600">
              <span>Ticket: {registration.ticketCode}</span>
              <span className="text-base font-bold text-slate-900">
                {formatAmount(registration.amount, registration.currency)}
              </span>
            </div>
          </div>

          {apiError && (
            <Alert variant="error" onDismiss={resetApiError}>
              {apiError}
            </Alert>
          )}

          {failedPaymentMessage && (
            <Alert variant="warning">{failedPaymentMessage}</Alert>
          )}

          <SelectField
            label="Payment Method"
            required
            options={PAID_PAYMENT_METHOD_OPTIONS}
            value={values.method}
            disabled={processing}
            onChange={(e) => handleFieldChange('method', e.target.value)}
            error={errors.method}
          />

          <SelectField
            label="Simulated Gateway Outcome"
            required
            options={SIMULATED_OUTCOME_OPTIONS}
            value={values.outcome}
            disabled={processing}
            onChange={(e) => handleFieldChange('outcome', e.target.value)}
            error={errors.outcome}
            hint="Select whether the simulated payment gateway should approve or decline this attempt."
          />

          {isSimulatingFailure && (
            <TextareaField
              label="Simulated Failure Reason"
              rows={2}
              maxLength={500}
              placeholder="Optional (e.g. Insufficient funds)"
              value={values.failureReason}
              disabled={processing}
              onChange={(e) => handleFieldChange('failureReason', e.target.value)}
              error={errors.failureReason}
            />
          )}
        </form>
      )}
    </Modal>
  )
}
