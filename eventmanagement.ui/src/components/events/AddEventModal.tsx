import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { useApiRequest } from '../../hooks/useApiRequest'
import { useToast } from '../../hooks/useToast'
import { categoriesService } from '../../services/categories.service'
import { eventsService } from '../../services/events.service'
import {
  EventStatusValues,
  type Category,
  type CreateEventRequest,
  type EventDetails,
} from '../../types/api.types'
import {
  Alert,
  Button,
  InputField,
  Modal,
  SelectField,
  TextareaField,
  type SelectOption,
} from '../ui'
import {
  INITIAL_EVENT_FORM_VALUES,
  toCreateEventRequest,
  validateEventForm,
  type EventFormErrors,
  type EventFormValues,
} from './eventForm'

interface AddEventModalProps {
  open: boolean
  onClose: () => void
  onCreated: (created: EventDetails) => void
}

const STATUS_OPTIONS: SelectOption[] = [
  { value: String(EventStatusValues.Draft), label: 'Draft' },
  { value: String(EventStatusValues.Published), label: 'Published' },
]

export function AddEventModal({ open, onClose, onCreated }: AddEventModalProps) {
  const { showToast } = useToast()
  const [values, setValues] = useState<EventFormValues>(INITIAL_EVENT_FORM_VALUES)
  const [errors, setErrors] = useState<EventFormErrors>({})

  const {
    data: categories,
    loading: loadingCategories,
    error: categoriesError,
    execute: loadCategories,
  } = useApiRequest<Category[]>((signal) => categoriesService.getAll(false, signal))

  const {
    loading: submitting,
    error: submitError,
    execute: createEvent,
    reset: resetCreateRequest,
  } = useApiRequest<EventDetails, [CreateEventRequest]>((signal, payload) =>
    eventsService.create(payload, signal),
  )

  useEffect(() => {
    if (open) {
      void loadCategories()
    }
  }, [open, loadCategories])

  const resetForm = useCallback(() => {
    setValues(INITIAL_EVENT_FORM_VALUES)
    setErrors({})
    resetCreateRequest()
  }, [resetCreateRequest])

  const handleClose = useCallback(() => {
    if (submitting) return
    resetForm()
    onClose()
  }, [submitting, resetForm, onClose])

  const handleFieldChange = <K extends keyof EventFormValues>(
    field: K,
    value: EventFormValues[K],
  ) => {
    setValues((prev) => ({ ...prev, [field]: value }))
    setErrors((prev) => {
      if (!prev[field]) return prev
      const next = { ...prev }
      delete next[field]
      return next
    })
  }

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()

    const validationErrors = validateEventForm(values)
    if (Object.keys(validationErrors).length > 0) {
      setErrors(validationErrors)
      return
    }

    const created = await createEvent(toCreateEventRequest(values))
    if (created) {
      showToast('Event created successfully.', 'success')
      resetForm()
      onClose()
      onCreated(created)
    }
  }

  const categoryOptions: SelectOption[] = (categories ?? [])
    .filter((c) => Boolean(c.id))
    .map((c) => ({
      value: c.id!,
      label: c.name ?? 'Unnamed Category',
    }))

  return (
    <Modal
      open={open}
      title="Add Event"
      onClose={handleClose}
      size="lg"
      closeDisabled={submitting}
      footer={
        <Button
          type="submit"
          form="add-event-form"
          variant="primary"
          loading={submitting}
          loadingText="Saving..."
        >
          Create Event
        </Button>
      }
    >
      <form id="add-event-form" onSubmit={handleSubmit} noValidate className="space-y-5">
        {submitError && <Alert variant="error">{submitError}</Alert>}
        {categoriesError && (
          <Alert variant="warning">{`Failed to load categories: ${categoriesError}`}</Alert>
        )}

        {/* Basic Information */}
        <section className="space-y-4">
          <h3 className="text-sm font-semibold text-slate-700">
            Basic Information
          </h3>

          <InputField
            label="Event Title"
            placeholder="e.g. React Summit 2026"
            required
            maxLength={200}
            value={values.title}
            onChange={(e) => handleFieldChange('title', e.target.value)}
            error={errors.title}
          />

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <SelectField
              label="Category"
              required
              placeholder={loadingCategories ? 'Loading categories...' : 'Select a category'}
              options={categoryOptions}
              disabled={loadingCategories}
              value={values.categoryId}
              onChange={(e) => handleFieldChange('categoryId', e.target.value)}
              error={errors.categoryId}
            />

            <SelectField
              label="Status"
              options={STATUS_OPTIONS}
              value={values.status}
              onChange={(e) => handleFieldChange('status', e.target.value)}
              error={errors.status}
            />
          </div>

          <TextareaField
            label="Description"
            placeholder="Describe the event agenda, speakers, and what attendees can expect..."
            required
            rows={3}
            maxLength={4000}
            value={values.description}
            onChange={(e) => handleFieldChange('description', e.target.value)}
            error={errors.description}
          />
        </section>

        {/* Location / Format */}
        <section className="space-y-4 border-t border-slate-200 pt-4">
          <div className="flex items-center justify-between">
            <h3 className="text-sm font-semibold text-slate-700">
              Location & Format
            </h3>
            <label className="inline-flex cursor-pointer items-center gap-2 text-sm font-medium text-slate-700">
              <input
                type="checkbox"
                className="h-4 w-4 rounded border-slate-300 text-blue-600 focus:ring-blue-500"
                checked={values.isOnline}
                onChange={(e) => handleFieldChange('isOnline', e.target.checked)}
              />
              Online event
            </label>
          </div>

          {values.isOnline ? (
            <InputField
              label="Online Event URL"
              type="url"
              placeholder="https://meet.example.com/event"
              required
              maxLength={500}
              value={values.onlineUrl}
              onChange={(e) => handleFieldChange('onlineUrl', e.target.value)}
              error={errors.onlineUrl}
            />
          ) : (
            <div className="space-y-4">
              <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
                <InputField
                  label="Venue Name"
                  placeholder="e.g. Grand Convention Center"
                  required
                  maxLength={200}
                  value={values.venueName}
                  onChange={(e) => handleFieldChange('venueName', e.target.value)}
                  error={errors.venueName}
                />
                <InputField
                  label="City"
                  placeholder="e.g. San Francisco"
                  maxLength={100}
                  value={values.city}
                  onChange={(e) => handleFieldChange('city', e.target.value)}
                  error={errors.city}
                />
              </div>
              <InputField
                label="Address"
                placeholder="e.g. 747 Howard St"
                maxLength={300}
                value={values.address}
                onChange={(e) => handleFieldChange('address', e.target.value)}
                error={errors.address}
              />
            </div>
          )}
        </section>

        {/* Schedule */}
        <section className="space-y-4 border-t border-slate-200 pt-4">
          <h3 className="text-sm font-semibold text-slate-700">
            Schedule
          </h3>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <InputField
              label="Start Date & Time"
              type="datetime-local"
              required
              value={values.startAt}
              onChange={(e) => handleFieldChange('startAt', e.target.value)}
              error={errors.startAt}
            />
            <InputField
              label="End Date & Time"
              type="datetime-local"
              required
              value={values.endAt}
              onChange={(e) => handleFieldChange('endAt', e.target.value)}
              error={errors.endAt}
            />
          </div>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <InputField
              label="Registration Start"
              type="datetime-local"
              hint="Optional (must pair with Registration End)"
              value={values.registrationStartAt}
              onChange={(e) => handleFieldChange('registrationStartAt', e.target.value)}
              error={errors.registrationStartAt}
            />
            <InputField
              label="Registration End"
              type="datetime-local"
              hint="Optional (cannot be after event start)"
              value={values.registrationEndAt}
              onChange={(e) => handleFieldChange('registrationEndAt', e.target.value)}
              error={errors.registrationEndAt}
            />
          </div>
        </section>

        {/* Tickets & Capacity */}
        <section className="space-y-4 border-t border-slate-200 pt-4">
          <h3 className="text-sm font-semibold text-slate-700">
            Tickets & Capacity
          </h3>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
            <InputField
              label="Capacity"
              type="number"
              min={1}
              step={1}
              required
              placeholder="e.g. 100"
              value={values.capacity}
              onChange={(e) => handleFieldChange('capacity', e.target.value)}
              error={errors.capacity}
            />
            <InputField
              label="Ticket Price"
              type="number"
              min={0}
              step="0.01"
              required
              placeholder="0.00"
              hint="Enter 0 for free events"
              value={values.ticketPrice}
              onChange={(e) => handleFieldChange('ticketPrice', e.target.value)}
              error={errors.ticketPrice}
            />
            <InputField
              label="Currency"
              type="text"
              required
              maxLength={3}
              placeholder="USD"
              value={values.currency}
              onChange={(e) => handleFieldChange('currency', e.target.value.toUpperCase())}
              error={errors.currency}
            />
          </div>
        </section>
      </form>
    </Modal>
  )
}
