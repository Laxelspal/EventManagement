import {
  useCallback,
  useEffect,
  useRef,
  useState,
  type ChangeEvent,
  type FormEvent,
} from 'react'
import { useApiRequest } from '../../hooks/useApiRequest'
import { useToast } from '../../hooks/useToast'
import { categoriesService } from '../../services/categories.service'
import { eventsService, resolveEventImageUrl } from '../../services/events.service'
import {
  EventStatusValues,
  type Category,
  type CreateEventRequest,
  type EventDetails,
  type UpdateEventRequest,
} from '../../types/api.types'
import {
  Alert,
  Button,
  InputField,
  Modal,
  SelectField,
  Spinner,
  TextareaField,
  type SelectOption,
} from '../ui'
import {
  EVENT_IMAGE_ACCEPT,
  fromEventDetails,
  INITIAL_EVENT_FORM_VALUES,
  toEventWriteRequest,
  validateEventForm,
  validateEventImageFile,
  type EventFormErrors,
  type EventFormValues,
} from './eventForm'

interface AddEventModalProps {
  open: boolean
  eventId?: string | null
  onClose: () => void
  onSaved: (saved: EventDetails) => void
}

const CREATE_STATUS_OPTIONS: SelectOption[] = [
  { value: String(EventStatusValues.Draft), label: 'Draft' },
  { value: String(EventStatusValues.Published), label: 'Published' },
]

const EDIT_STATUS_OPTIONS: SelectOption[] = [
  ...CREATE_STATUS_OPTIONS,
  { value: String(EventStatusValues.Completed), label: 'Completed' },
]

export function AddEventModal({ open, eventId, onClose, onSaved }: AddEventModalProps) {
  const isEdit = Boolean(eventId)
  const { showToast } = useToast()
  const [values, setValues] = useState<EventFormValues>(INITIAL_EVENT_FORM_VALUES)
  const [errors, setErrors] = useState<EventFormErrors>({})
  const [existingImageUrl, setExistingImageUrl] = useState<string | null>(null)
  const [selectedImageFile, setSelectedImageFile] = useState<File | null>(null)
  const [previewUrl, setPreviewUrl] = useState<string | null>(null)
  const [removeExistingImage, setRemoveExistingImage] = useState(false)
  const [imageError, setImageError] = useState<string | undefined>(undefined)
  const [createdEventId, setCreatedEventId] = useState<string | null>(null)
  const fileInputRef = useRef<HTMLInputElement | null>(null)

  const effectiveEventId = eventId ?? createdEventId

  const {
    data: categories,
    loading: loadingCategories,
    error: categoriesError,
    execute: loadCategories,
  } = useApiRequest<Category[]>((signal) => categoriesService.getAll(false, signal))

  const {
    loading: loadingEvent,
    error: loadEventError,
    execute: loadEventDetails,
    reset: resetLoadEvent,
  } = useApiRequest<EventDetails, [string]>((signal, id) =>
    eventsService.getById(id, signal),
  )

  const {
    loading: submitting,
    error: submitError,
    execute: saveEvent,
    reset: resetSaveRequest,
  } = useApiRequest<
    EventDetails,
    [CreateEventRequest & UpdateEventRequest, string | null, File | null, boolean]
  >(async (signal, payload, id, imageFile, shouldRemoveImage) => {
    const saved = id
      ? await eventsService.update(id, payload, signal)
      : await eventsService.create(payload, signal)

    if (!id && saved.id) {
      setCreatedEventId(saved.id)
    }

    if (saved.id && imageFile) {
      return eventsService.uploadImage(saved.id, imageFile, signal)
    }

    if (saved.id && shouldRemoveImage) {
      return eventsService.deleteImage(saved.id, signal)
    }

    return saved
  })

  useEffect(() => {
    return () => {
      if (previewUrl) {
        URL.revokeObjectURL(previewUrl)
      }
    }
  }, [previewUrl])

  useEffect(() => {
    if (!open) return

    void loadCategories()

    if (eventId) {
      void loadEventDetails(eventId).then((details) => {
        if (details) {
          setValues(fromEventDetails(details))
          setExistingImageUrl(details.imageUrl ?? null)
          setRemoveExistingImage(false)
          setSelectedImageFile(null)
          setPreviewUrl(null)
          setImageError(undefined)
          setErrors({})
        }
      })
    }
  }, [open, eventId, loadCategories, loadEventDetails])

  const clearSelectedFile = useCallback(() => {
    setSelectedImageFile(null)
    setPreviewUrl((prev) => {
      if (prev) URL.revokeObjectURL(prev)
      return null
    })
    setImageError(undefined)
    if (fileInputRef.current) {
      fileInputRef.current.value = ''
    }
  }, [])

  const resetForm = useCallback(() => {
    setValues(INITIAL_EVENT_FORM_VALUES)
    setErrors({})
    setExistingImageUrl(null)
    setRemoveExistingImage(false)
    setCreatedEventId(null)
    clearSelectedFile()
    resetLoadEvent()
    resetSaveRequest()
  }, [clearSelectedFile, resetLoadEvent, resetSaveRequest])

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

  const handleImageChange = (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0] ?? null
    if (!file) {
      clearSelectedFile()
      return
    }

    const validationError = validateEventImageFile(file)
    if (validationError) {
      clearSelectedFile()
      setImageError(validationError)
      return
    }

    setImageError(undefined)
    setRemoveExistingImage(false)
    setSelectedImageFile(file)
    setPreviewUrl((prev) => {
      if (prev) URL.revokeObjectURL(prev)
      return URL.createObjectURL(file)
    })
  }

  const handleRemoveImage = () => {
    if (selectedImageFile) {
      clearSelectedFile()
      return
    }
    setRemoveExistingImage(true)
    setImageError(undefined)
  }

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()

    const validationErrors = validateEventForm(values, {
      isEdit: isEdit || Boolean(createdEventId),
    })
    if (Object.keys(validationErrors).length > 0 || imageError) {
      setErrors(validationErrors)
      return
    }

    const saved = await saveEvent(
      toEventWriteRequest(values),
      effectiveEventId ?? null,
      selectedImageFile,
      removeExistingImage && Boolean(existingImageUrl),
    )
    if (saved) {
      showToast(
        isEdit ? 'Event updated successfully.' : 'Event created successfully.',
        'success',
      )
      resetForm()
      onClose()
      onSaved(saved)
    }
  }

  const categoryOptions: SelectOption[] = (categories ?? [])
    .filter((c) => Boolean(c.id))
    .map((c) => ({
      value: c.id!,
      label: c.name ?? 'Unnamed Category',
    }))

  const statusOptions = isEdit ? EDIT_STATUS_OPTIONS : CREATE_STATUS_OPTIONS
  const isFormBlocked = loadingEvent || Boolean(loadEventError)

  return (
    <Modal
      open={open}
      title={isEdit ? 'Edit Event' : 'Add Event'}
      onClose={handleClose}
      size="lg"
      submitFormId="add-event-form"
      submitLabel={isEdit ? 'Save Changes' : 'Create Event'}
      submitDisabled={isFormBlocked}
      submitLoading={submitting}
      submitLoadingText="Saving..."
    >
      {loadingEvent ? (
        <Spinner centered size="lg" label="Loading event details..." />
      ) : loadEventError ? (
        <Alert variant="error">{`Failed to load event details: ${loadEventError}`}</Alert>
      ) : (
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
              options={statusOptions}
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

          <div className="space-y-2">
            <label
              htmlFor="event-image-input"
              className="block text-[13px] font-medium text-slate-900"
            >
              Event Image
            </label>
            <input
              ref={fileInputRef}
              id="event-image-input"
              type="file"
              accept={EVENT_IMAGE_ACCEPT}
              disabled={submitting}
              onChange={handleImageChange}
              className="block w-full cursor-pointer rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm text-slate-700 file:mr-3 file:cursor-pointer file:rounded-md file:border-0 file:bg-blue-50 file:px-3 file:py-1 file:text-xs file:font-medium file:text-blue-700 hover:file:bg-blue-100 disabled:cursor-not-allowed disabled:opacity-60"
            />
            {imageError ? (
              <span className="block text-xs text-red-600">{imageError}</span>
            ) : (
              <span className="block text-xs text-slate-500">
                Optional. JPG, PNG, or WEBP up to 5 MB.
              </span>
            )}

            {(previewUrl || (!removeExistingImage && existingImageUrl)) && (
              <div className="flex items-center gap-3 rounded-lg border border-slate-200 bg-slate-50 p-2.5">
                <img
                  src={previewUrl ?? resolveEventImageUrl(existingImageUrl) ?? ''}
                  alt="Event preview"
                  className="h-16 w-24 rounded-md object-cover"
                />
                <div className="min-w-0 flex-1 text-xs text-slate-600">
                  <div className="truncate font-medium text-slate-800">
                    {selectedImageFile ? selectedImageFile.name : 'Current event image'}
                  </div>
                  {selectedImageFile && (
                    <div>{(selectedImageFile.size / 1024).toFixed(1)} KB</div>
                  )}
                </div>
                <Button
                  type="button"
                  variant="secondary"
                  size="sm"
                  disabled={submitting}
                  onClick={handleRemoveImage}
                >
                  Remove
                </Button>
              </div>
            )}
          </div>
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
      )}
    </Modal>
  )
}
