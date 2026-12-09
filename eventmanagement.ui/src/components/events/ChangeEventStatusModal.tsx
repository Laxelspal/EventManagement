import { useCallback, useState, type FormEvent } from 'react'
import { useApiRequest } from '../../hooks/useApiRequest'
import { useToast } from '../../hooks/useToast'
import { eventsService } from '../../services/events.service'
import {
  EventStatusValues,
  type EventDetails,
  type EventStatus,
} from '../../types/api.types'
import { Alert, Modal, SelectField, type SelectOption } from '../ui'
import { getAvailableStatusTransitions } from './eventPermissions'

const STATUS_LABELS: Record<EventStatus, string> = {
  [EventStatusValues.Draft]: 'Draft',
  [EventStatusValues.Published]: 'Published',
  [EventStatusValues.Cancelled]: 'Cancelled',
  [EventStatusValues.Completed]: 'Completed',
}

interface ChangeEventStatusModalProps {
  open: boolean
  event: Pick<EventDetails, 'id' | 'title' | 'status' | 'registeredCount'> | null
  onClose: () => void
  onStatusChanged: (updated: EventDetails) => void
}

export function ChangeEventStatusModal({
  open,
  event,
  onClose,
  onStatusChanged,
}: ChangeEventStatusModalProps) {
  const { showToast } = useToast()
  const availableTransitions = getAvailableStatusTransitions(event?.status)
  const [selectedStatus, setSelectedStatus] = useState<string>('')

  const {
    loading: submitting,
    error: apiError,
    execute: submitStatusChange,
    reset: resetApiError,
  } = useApiRequest<EventDetails, [string, EventStatus]>((signal, id, status) =>
    eventsService.updateStatus(id, { status }, signal),
  )

  const defaultStatus =
    availableTransitions.length > 0 ? String(availableTransitions[0]) : ''
  const effectiveSelectedStatus = availableTransitions.some(
    (s) => String(s) === selectedStatus,
  )
    ? selectedStatus
    : defaultStatus

  const handleClose = useCallback(() => {
    if (submitting) return
    setSelectedStatus('')
    resetApiError()
    onClose()
  }, [submitting, resetApiError, onClose, setSelectedStatus])

  const handleSubmit = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault()
    if (!event?.id || !effectiveSelectedStatus || submitting) return

    const nextStatus = Number(effectiveSelectedStatus) as EventStatus
    const updated = await submitStatusChange(event.id, nextStatus)
    if (updated) {
      showToast(
        `Event status changed to ${STATUS_LABELS[nextStatus] ?? 'updated status'}.`,
        'success',
      )
      setSelectedStatus('')
      resetApiError()
      onStatusChanged(updated)
    }
  }

  const statusOptions: SelectOption[] = availableTransitions.map((status) => ({
    value: String(status),
    label: STATUS_LABELS[status],
  }))

  const currentStatusLabel =
    event?.status !== undefined
      ? (STATUS_LABELS[event.status] ?? 'Unknown')
      : 'Unknown'

  const isRevertingToDraftWithRegistrations =
    event?.status === EventStatusValues.Published &&
    Number(effectiveSelectedStatus) === EventStatusValues.Draft &&
    Number(event.registeredCount ?? 0) > 0

  return (
    <Modal
      open={open && Boolean(event)}
      title="Change Event Status"
      onClose={handleClose}
      cancelLabel="Cancel"
      submitFormId="change-event-status-form"
      submitLabel="Update Status"
      submitDisabled={!effectiveSelectedStatus || statusOptions.length === 0}
      submitLoading={submitting}
      submitLoadingText="Updating..."
    >
      {event && (
        <form
          id="change-event-status-form"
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
            Update the status for{' '}
            <span className="font-semibold text-slate-900">
              {event.title || 'this event'}
            </span>
            . Current status:{' '}
            <span className="font-semibold text-slate-900">
              {currentStatusLabel}
            </span>
            .
          </p>

          <SelectField
            label="New Status"
            options={statusOptions}
            value={effectiveSelectedStatus}
            disabled={submitting || statusOptions.length === 0}
            onChange={(e) => setSelectedStatus(e.target.value)}
          />

          {isRevertingToDraftWithRegistrations && (
            <Alert variant="warning">
              This event has active registrations and cannot be reverted to Draft.
            </Alert>
          )}
        </form>
      )}
    </Modal>
  )
}
