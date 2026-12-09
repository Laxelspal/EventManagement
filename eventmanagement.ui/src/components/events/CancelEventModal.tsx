import { useCallback, useEffect } from 'react'
import { useApiRequest } from '../../hooks/useApiRequest'
import { useToast } from '../../hooks/useToast'
import { eventsService } from '../../services/events.service'
import type { EventDetails } from '../../types/api.types'
import { Alert, Modal } from '../ui'

interface CancelEventModalProps {
  open: boolean
  event: Pick<EventDetails, 'id' | 'title' | 'registeredCount'> | null
  onClose: () => void
  onCancelled: () => void
}

export function CancelEventModal({
  open,
  event,
  onClose,
  onCancelled,
}: CancelEventModalProps) {
  const { showToast } = useToast()

  const {
    loading: cancelling,
    error: apiError,
    execute: submitCancel,
    reset: resetApiError,
  } = useApiRequest<boolean, [string]>(async (signal, id) => {
    await eventsService.cancel(id, signal)
    return true
  })

  useEffect(() => {
    if (open) {
      resetApiError()
    }
  }, [open, resetApiError])

  const handleClose = useCallback(() => {
    if (cancelling) return
    resetApiError()
    onClose()
  }, [cancelling, resetApiError, onClose])

  const handleConfirm = async () => {
    if (!event?.id || cancelling) return
    const ok = await submitCancel(event.id)
    if (ok) {
      showToast('Event cancelled successfully.', 'info')
      resetApiError()
      onCancelled()
    }
  }

  const registeredCount = Number(event?.registeredCount ?? 0)

  return (
    <Modal
      open={open && Boolean(event)}
      title="Cancel Event"
      onClose={handleClose}
      cancelLabel="Keep Event"
      submitLabel="Confirm Cancel"
      submitVariant="danger"
      submitLoading={cancelling}
      submitLoadingText="Cancelling..."
      onSubmit={() => void handleConfirm()}
    >
      {event && (
        <div className="space-y-4">
          {apiError && (
            <Alert variant="error" onDismiss={resetApiError}>
              {apiError}
            </Alert>
          )}

          <p className="m-0 text-sm text-slate-700">
            Are you sure you want to cancel{' '}
            <span className="font-semibold text-slate-900">
              {event.title || 'this event'}
            </span>
            ?
          </p>

          <Alert variant="warning">
            Cancelled events cannot be edited or reopened, and new registrations will be
            disabled.
            {registeredCount > 0
              ? ` There ${registeredCount === 1 ? 'is' : 'are'} currently ${registeredCount} active ${registeredCount === 1 ? 'registration' : 'registrations'}.`
              : ''}
          </Alert>
        </div>
      )}
    </Modal>
  )
}
