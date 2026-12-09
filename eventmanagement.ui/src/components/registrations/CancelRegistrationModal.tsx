import { useCallback, useState, type FormEvent } from 'react'
import { useApiRequest } from '../../hooks/useApiRequest'
import { useToast } from '../../hooks/useToast'
import { registrationsService } from '../../services/registrations.service'
import {
  RegistrationStatusValues,
  type RegistrationItem,
  type RegistrationStatus,
} from '../../types/api.types'
import { Alert, Modal, TextareaField } from '../ui'

export interface CancellableRegistrationSummary {
  registrationId: string
  eventTitle: string
  ticketCode: string
  unitPrice: number
  status: RegistrationStatus
}

interface CancelRegistrationModalProps {
  open: boolean
  registration: CancellableRegistrationSummary | null
  onClose: () => void
  onCancelled: (updated: RegistrationItem) => void
}

export function CancelRegistrationModal({
  open,
  registration,
  onClose,
  onCancelled,
}: CancelRegistrationModalProps) {
  const { showToast } = useToast()
  const [reason, setReason] = useState('')
  const [reasonError, setReasonError] = useState<string | undefined>(undefined)

  const {
    loading: cancelling,
    error: apiError,
    execute: submitCancel,
    reset: resetApiError,
  } = useApiRequest<RegistrationItem, [string, string | undefined]>(
    (signal, id, cancelReason) =>
      registrationsService.cancel(
        id,
        cancelReason ? { reason: cancelReason } : undefined,
        signal,
      ),
  )

  const resetForm = useCallback(() => {
    setReason('')
    setReasonError(undefined)
    resetApiError()
  }, [resetApiError])

  const handleClose = useCallback(() => {
    if (cancelling) return
    resetForm()
    onClose()
  }, [cancelling, resetForm, onClose])

  const handleSubmit = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault()
    if (!registration || cancelling) return

    const trimmed = reason.trim()
    if (trimmed.length > 500) {
      setReasonError('Cancellation reason must be 500 characters or fewer.')
      return
    }

    const updated = await submitCancel(
      registration.registrationId,
      trimmed || undefined,
    )

    if (updated) {
      const willRefund =
        registration.unitPrice > 0 &&
        registration.status === RegistrationStatusValues.Confirmed
      showToast(
        willRefund
          ? 'Registration cancelled and payment refunded.'
          : 'Registration cancelled successfully.',
        'info',
      )
      resetForm()
      onCancelled(updated)
    }
  }

  const isPaidConfirmed =
    Boolean(registration) &&
    Number(registration?.unitPrice ?? 0) > 0 &&
    registration?.status === RegistrationStatusValues.Confirmed

  return (
    <Modal
      open={open && Boolean(registration)}
      title="Cancel Registration"
      onClose={handleClose}
      cancelLabel="Keep Ticket"
      submitFormId="cancel-registration-form"
      submitLabel="Cancel Registration"
      submitVariant="danger"
      submitLoading={cancelling}
      submitLoadingText="Cancelling..."
    >
      {registration && (
        <form
          id="cancel-registration-form"
          onSubmit={handleSubmit}
          noValidate
          className="space-y-4"
        >
          {apiError && (
            <Alert variant="error" onDismiss={resetApiError}>
              {apiError}
            </Alert>
          )}

          <p className="m-0 text-sm text-slate-700">
            Are you sure you want to cancel ticket{' '}
            <span className="font-semibold text-slate-900">
              {registration.ticketCode}
            </span>{' '}
            for{' '}
            <span className="font-semibold text-slate-900">
              {registration.eventTitle}
            </span>
            ?
          </p>

          {isPaidConfirmed && (
            <Alert variant="info">
              Your completed payment for this registration will be automatically
              marked as refunded.
            </Alert>
          )}

          <TextareaField
            label="Reason (Optional)"
            rows={3}
            maxLength={500}
            placeholder="Let us know why you are cancelling..."
            value={reason}
            disabled={cancelling}
            onChange={(e) => {
              setReason(e.target.value)
              if (reasonError) setReasonError(undefined)
            }}
            error={reasonError}
          />
        </form>
      )}
    </Modal>
  )
}
