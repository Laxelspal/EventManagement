import { useCallback, useEffect } from 'react'
import { useApiRequest } from '../../hooks/useApiRequest'
import { useToast } from '../../hooks/useToast'
import { eventsService } from '../../services/events.service'
import type { EventDetails } from '../../types/api.types'
import { Alert, Modal } from '../ui'

interface DeleteEventModalProps {
  open: boolean
  event: Pick<EventDetails, 'id' | 'title' | 'registeredCount'> | null
  onClose: () => void
  onDeleted: () => void
}

export function DeleteEventModal({
  open,
  event,
  onClose,
  onDeleted,
}: DeleteEventModalProps) {
  const { showToast } = useToast()

  const {
    loading: deleting,
    error: apiError,
    execute: submitDelete,
    reset: resetApiError,
  } = useApiRequest<boolean, [string]>(async (signal, id) => {
    await eventsService.remove(id, signal)
    return true
  })

  useEffect(() => {
    if (open) {
      resetApiError()
    }
  }, [open, resetApiError])

  const handleClose = useCallback(() => {
    if (deleting) return
    resetApiError()
    onClose()
  }, [deleting, resetApiError, onClose])

  const handleConfirm = async () => {
    if (!event?.id || deleting) return
    const ok = await submitDelete(event.id)
    if (ok) {
      showToast('Event deleted successfully.', 'success')
      resetApiError()
      onDeleted()
    }
  }

  const registeredCount = Number(event?.registeredCount ?? 0)

  return (
    <Modal
      open={open && Boolean(event)}
      title="Delete Event"
      onClose={handleClose}
      cancelLabel="Cancel"
      submitLabel="Delete Event"
      submitVariant="danger"
      submitLoading={deleting}
      submitLoadingText="Deleting..."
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
            Are you sure you want to permanently delete{' '}
            <span className="font-semibold text-slate-900">
              {event.title || 'this event'}
            </span>
            ? This action cannot be undone.
          </p>

          {registeredCount > 0 && (
            <Alert variant="warning">
              This event has existing registrations and cannot be deleted. Cancel the
              event instead.
            </Alert>
          )}
        </div>
      )}
    </Modal>
  )
}
