import {
  EventStatusValues,
  type CreateEventRequest,
  type EventDetails,
  type EventStatus,
  type UpdateEventRequest,
} from '../../types/api.types'

export interface EventFormValues {
  title: string
  categoryId: string
  description: string
  isOnline: boolean
  venueName: string
  address: string
  city: string
  onlineUrl: string
  startAt: string
  endAt: string
  registrationStartAt: string
  registrationEndAt: string
  capacity: string
  ticketPrice: string
  currency: string
  status: string
}

export type EventFormErrors = Partial<Record<keyof EventFormValues, string>>

export const INITIAL_EVENT_FORM_VALUES: EventFormValues = {
  title: '',
  categoryId: '',
  description: '',
  isOnline: false,
  venueName: '',
  address: '',
  city: '',
  onlineUrl: '',
  startAt: '',
  endAt: '',
  registrationStartAt: '',
  registrationEndAt: '',
  capacity: '50',
  ticketPrice: '0',
  currency: 'USD',
  status: String(EventStatusValues.Draft),
}

function isValidHttpUrl(value: string): boolean {
  try {
    const url = new URL(value)
    return url.protocol === 'http:' || url.protocol === 'https:'
  } catch {
    return false
  }
}

function pad2(value: number): string {
  return String(value).padStart(2, '0')
}

export function toDateTimeLocalValue(isoUtc?: string | null): string {
  if (!isoUtc) return ''
  const date = new Date(isoUtc)
  if (Number.isNaN(date.getTime())) return ''
  return `${date.getFullYear()}-${pad2(date.getMonth() + 1)}-${pad2(date.getDate())}T${pad2(date.getHours())}:${pad2(date.getMinutes())}`
}

export function fromEventDetails(details: EventDetails): EventFormValues {
  return {
    title: details.title ?? '',
    categoryId: details.category?.id ?? '',
    description: details.description ?? '',
    isOnline: Boolean(details.isOnline),
    venueName: details.venueName ?? '',
    address: details.address ?? '',
    city: details.city ?? '',
    onlineUrl: details.onlineUrl ?? '',
    startAt: toDateTimeLocalValue(details.startAtUtc),
    endAt: toDateTimeLocalValue(details.endAtUtc),
    registrationStartAt: toDateTimeLocalValue(details.registrationStartAtUtc),
    registrationEndAt: toDateTimeLocalValue(details.registrationEndAtUtc),
    capacity: details.capacity !== undefined ? String(details.capacity) : '',
    ticketPrice: details.ticketPrice !== undefined ? String(details.ticketPrice) : '0',
    currency: details.currency ?? 'USD',
    status: String(details.status ?? EventStatusValues.Draft),
  }
}

export function validateEventForm(
  values: EventFormValues,
  options: { isEdit?: boolean } = {},
): EventFormErrors {
  const errors: EventFormErrors = {}
  const now = new Date()

  const title = values.title.trim()
  if (!title) {
    errors.title = 'Event title is required.'
  } else if (title.length > 200) {
    errors.title = 'Event title must be 200 characters or fewer.'
  }

  if (!values.categoryId) {
    errors.categoryId = 'Please select a category.'
  }

  const description = values.description.trim()
  if (!description) {
    errors.description = 'Event description is required.'
  } else if (description.length > 4000) {
    errors.description = 'Description must be 4000 characters or fewer.'
  }

  if (values.isOnline) {
    const onlineUrl = values.onlineUrl.trim()
    if (!onlineUrl) {
      errors.onlineUrl = 'Online URL is required for online events.'
    } else if (onlineUrl.length > 500) {
      errors.onlineUrl = 'Online URL must be 500 characters or fewer.'
    } else if (!isValidHttpUrl(onlineUrl)) {
      errors.onlineUrl = 'Enter a valid http:// or https:// URL.'
    }
  } else {
    const venueName = values.venueName.trim()
    if (!venueName) {
      errors.venueName = 'Venue name is required for in-person events.'
    } else if (venueName.length > 200) {
      errors.venueName = 'Venue name must be 200 characters or fewer.'
    }
    if (values.address.trim().length > 300) {
      errors.address = 'Address must be 300 characters or fewer.'
    }
    if (values.city.trim().length > 100) {
      errors.city = 'City must be 100 characters or fewer.'
    }
  }

  const startDate = values.startAt ? new Date(values.startAt) : null
  const endDate = values.endAt ? new Date(values.endAt) : null

  if (!startDate || Number.isNaN(startDate.getTime())) {
    errors.startAt = 'Start date and time is required.'
  } else if (!options.isEdit && startDate <= now) {
    errors.startAt = 'Start date and time must be in the future.'
  }

  if (!endDate || Number.isNaN(endDate.getTime())) {
    errors.endAt = 'End date and time is required.'
  } else if (startDate && !Number.isNaN(startDate.getTime()) && endDate <= startDate) {
    errors.endAt = 'End date and time must be after start date and time.'
  }

  const hasRegStart = Boolean(values.registrationStartAt)
  const hasRegEnd = Boolean(values.registrationEndAt)
  if (hasRegStart !== hasRegEnd) {
    if (!hasRegStart) {
      errors.registrationStartAt = 'Registration start is required when registration end is set.'
    }
    if (!hasRegEnd) {
      errors.registrationEndAt = 'Registration end is required when registration start is set.'
    }
  } else if (hasRegStart && hasRegEnd) {
    const regStart = new Date(values.registrationStartAt)
    const regEnd = new Date(values.registrationEndAt)
    if (Number.isNaN(regStart.getTime())) {
      errors.registrationStartAt = 'Enter a valid registration start date.'
    }
    if (Number.isNaN(regEnd.getTime())) {
      errors.registrationEndAt = 'Enter a valid registration end date.'
    } else if (!Number.isNaN(regStart.getTime()) && regEnd <= regStart) {
      errors.registrationEndAt = 'Registration end must be after registration start.'
    } else if (startDate && !Number.isNaN(startDate.getTime()) && regEnd > startDate) {
      errors.registrationEndAt = 'Registration end cannot be after the event start time.'
    }
  }

  const capacity = Number(values.capacity)
  if (!values.capacity.trim() || !Number.isInteger(capacity) || capacity <= 0) {
    errors.capacity = 'Capacity must be a whole number greater than 0.'
  }

  const price = Number(values.ticketPrice)
  if (values.ticketPrice.trim() === '' || Number.isNaN(price) || price < 0) {
    errors.ticketPrice = 'Ticket price must be 0 or greater.'
  }

  const currency = values.currency.trim().toUpperCase()
  if (!/^[A-Z]{3}$/.test(currency)) {
    errors.currency = 'Currency must be a 3-letter ISO code (e.g. USD).'
  }

  return errors
}

export const EVENT_IMAGE_ACCEPT =
  '.jpg,.jpeg,.png,.webp,image/jpeg,image/png,image/webp'

export const MAX_EVENT_IMAGE_BYTES = 5 * 1024 * 1024

const ALLOWED_IMAGE_EXTENSIONS = new Set(['.jpg', '.jpeg', '.png', '.webp'])
const ALLOWED_IMAGE_MIME_TYPES = new Set([
  'image/jpeg',
  'image/jpg',
  'image/png',
  'image/webp',
])

export function validateEventImageFile(file: File): string | undefined {
  if (file.size <= 0) {
    return 'Selected image file is empty.'
  }

  if (file.size > MAX_EVENT_IMAGE_BYTES) {
    return 'Event image must be 5 MB or smaller.'
  }

  const dotIdx = file.name.lastIndexOf('.')
  const ext = dotIdx >= 0 ? file.name.slice(dotIdx).toLowerCase() : ''
  if (!ALLOWED_IMAGE_EXTENSIONS.has(ext)) {
    return 'Only JPG, JPEG, PNG, and WEBP images are allowed.'
  }

  if (file.type && !ALLOWED_IMAGE_MIME_TYPES.has(file.type.toLowerCase())) {
    return 'Invalid image format. Only JPG, PNG, and WEBP are allowed.'
  }

  return undefined
}

export function toEventWriteRequest(
  values: EventFormValues,
): CreateEventRequest & UpdateEventRequest {
  const trimOrNull = (val: string) => {
    const trimmed = val.trim()
    return trimmed ? trimmed : null
  }

  return {
    categoryId: values.categoryId,
    title: values.title.trim(),
    description: values.description.trim(),
    isOnline: values.isOnline,
    venueName: values.isOnline ? values.venueName.trim() || 'Online' : values.venueName.trim(),
    address: values.isOnline ? null : trimOrNull(values.address),
    city: values.isOnline ? null : trimOrNull(values.city),
    onlineUrl: values.isOnline ? trimOrNull(values.onlineUrl) : null,
    startAtUtc: new Date(values.startAt).toISOString(),
    endAtUtc: new Date(values.endAt).toISOString(),
    registrationStartAtUtc: values.registrationStartAt
      ? new Date(values.registrationStartAt).toISOString()
      : null,
    registrationEndAtUtc: values.registrationEndAt
      ? new Date(values.registrationEndAt).toISOString()
      : null,
    capacity: Number.parseInt(values.capacity, 10),
    ticketPrice: Number(values.ticketPrice),
    currency: values.currency.trim().toUpperCase(),
    status: Number(values.status) as EventStatus,
  }
}
