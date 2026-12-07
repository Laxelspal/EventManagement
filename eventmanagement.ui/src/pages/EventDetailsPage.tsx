import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { LoginModal } from '../components/auth/LoginModal'
import { Alert, Button, EmptyState, Spinner } from '../components/ui'
import { useAuth } from '../hooks/useAuth'
import { toApiError } from '../services/api/apiClient'
import { eventsService } from '../services/events.service'
import { EventStatusValues, type EventDetails } from '../types/api.types'

type EventDetailsWithCapacity = EventDetails & {
  registeredCount?: number
  remainingCapacity?: number
  isCurrentUserRegistered?: boolean
}

const STATUS_BADGES: Record<number, { label: string; className: string }> = {
  [EventStatusValues.Draft]: {
    label: 'Draft',
    className: 'bg-slate-100 text-slate-700',
  },
  [EventStatusValues.Published]: {
    label: 'Published',
    className: 'bg-emerald-50 text-emerald-700',
  },
  [EventStatusValues.Cancelled]: {
    label: 'Cancelled',
    className: 'bg-red-50 text-red-700',
  },
  [EventStatusValues.Completed]: {
    label: 'Completed',
    className: 'bg-blue-50 text-blue-700',
  },
}

const GUID_REGEX =
  /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i

function formatDate(value?: string | null): string {
  if (!value) return '—'
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return '—'
  return date.toLocaleDateString(undefined, {
    weekday: 'short',
    year: 'numeric',
    month: 'long',
    day: 'numeric',
  })
}

function formatTimeRange(start?: string | null, end?: string | null): string {
  if (!start) return '—'
  const startDate = new Date(start)
  if (Number.isNaN(startDate.getTime())) return '—'

  const startTime = startDate.toLocaleTimeString(undefined, {
    hour: '2-digit',
    minute: '2-digit',
  })

  if (!end) return startTime
  const endDate = new Date(end)
  if (Number.isNaN(endDate.getTime())) return startTime

  const endTime = endDate.toLocaleTimeString(undefined, {
    hour: '2-digit',
    minute: '2-digit',
  })

  return `${startTime} – ${endTime}`
}

function formatPrice(price?: number | string, currency?: string): string {
  const numeric = Number(price ?? 0)
  if (numeric === 0) return 'Free'
  return `${currency ?? 'USD'} ${numeric.toFixed(2)}`
}

export function EventDetailsPage() {
  const { id } = useParams<{ id: string }>()
  const { isAuthenticated, user } = useAuth()

  const [event, setEvent] = useState<EventDetailsWithCapacity | null>(null)
  const [notFound, setNotFound] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [reloadKey, setReloadKey] = useState(0)
  const [resolvedKey, setResolvedKey] = useState<string | null>(null)
  const [loginModalOpen, setLoginModalOpen] = useState(false)

  const isValidId = Boolean(id && GUID_REGEX.test(id))
  const requestKey = `${id ?? ''}:${user?.id ?? 'anon'}:${reloadKey}`
  const loading = isValidId && resolvedKey !== requestKey

  useEffect(() => {
    if (!id || !isValidId) return

    const controller = new AbortController()

    const fetchEvent = async () => {
      try {
        const data = await eventsService.getById(id, controller.signal)
        if (!controller.signal.aborted) {
          setEvent(data)
          setNotFound(false)
          setError(null)
          setResolvedKey(requestKey)
        }
      } catch (err: unknown) {
        const apiError = toApiError(err)
        if (apiError.isCanceled || controller.signal.aborted) return

        if (apiError.statusCode === 404) {
          setEvent(null)
          setNotFound(true)
          setError(null)
        } else {
          setEvent(null)
          setNotFound(false)
          setError(apiError.message)
        }
        setResolvedKey(requestKey)
      }
    }

    void fetchEvent()
    return () => controller.abort()
  }, [id, isValidId, requestKey])

  const handleRetry = () => {
    setReloadKey((prev) => prev + 1)
  }

  if (loading) {
    return (
      <div className="rounded-xl border border-slate-200 bg-white p-8">
        <Spinner centered size="lg" label="Loading event details..." />
      </div>
    )
  }

  if (!isValidId || notFound) {
    return (
      <div className="space-y-4">
        <Link
          to="/events"
          className="inline-flex items-center text-sm font-medium text-blue-600 hover:underline"
        >
          ← Back to Events
        </Link>
        <EmptyState
          title="Event not found"
          description="The event you are looking for does not exist or is no longer available."
          action={
            <Link to="/events" className="mt-2">
              <Button variant="primary">Browse Events</Button>
            </Link>
          }
        />
      </div>
    )
  }

  if (error || !event) {
    return (
      <div className="space-y-4">
        <Link
          to="/events"
          className="inline-flex items-center text-sm font-medium text-blue-600 hover:underline"
        >
          ← Back to Events
        </Link>
        <Alert variant="error">
          {error ?? 'Unable to load event details.'}
        </Alert>
        <div>
          <Button variant="secondary" onClick={handleRetry}>
            Retry
          </Button>
        </div>
      </div>
    )
  }

  const totalCapacity = Number(event.capacity ?? 0)
  const registeredCount = Number(event.registeredCount ?? 0)
  const remainingCapacity =
    event.remainingCapacity !== undefined
      ? Math.max(0, Number(event.remainingCapacity))
      : Math.max(0, totalCapacity - registeredCount)

  const fillPercent =
    totalCapacity > 0
      ? Math.min(100, Math.round((registeredCount / totalCapacity) * 100))
      : 0

  const isPublished = event.status === EventStatusValues.Published
  const isFull = remainingCapacity <= 0
  const isAlreadyRegistered = Boolean(event.isCurrentUserRegistered)
  const canRegister = isPublished && !isFull && !isAlreadyRegistered

  const statusBadge =
    STATUS_BADGES[event.status ?? EventStatusValues.Draft] ??
    STATUS_BADGES[EventStatusValues.Draft]

  const locationText = [event.venueName, event.address, event.city]
    .filter(Boolean)
    .join(', ')

  const handleRegisterClick = () => {
    if (!canRegister) return

    if (!isAuthenticated) {
      setLoginModalOpen(true)
      return
    }
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <Link
          to="/events"
          className="inline-flex items-center text-sm font-medium text-blue-600 hover:underline"
        >
          ← Back to Events
        </Link>
        <div className="flex flex-wrap items-center gap-2">
          {event.category?.name && (
            <span className="inline-flex rounded-full bg-slate-100 px-2.5 py-0.5 text-xs font-medium text-slate-700">
              {event.category.name}
            </span>
          )}
          <span
            className={`inline-flex rounded-full px-2.5 py-0.5 text-xs font-medium ${statusBadge.className}`}
          >
            {statusBadge.label}
          </span>
        </div>
      </div>

      <div>
        <h1 className="text-2xl font-semibold text-slate-900 sm:text-3xl">
          {event.title}
        </h1>
      </div>

      <div className="grid grid-cols-1 gap-6 lg:grid-cols-3">
        <div className="space-y-6 lg:col-span-2">
          <section className="rounded-xl border border-slate-200 bg-white p-6 shadow-xs">
            <h2 className="mb-3 text-base font-semibold text-slate-900">
              About This Event
            </h2>
            <p className="whitespace-pre-line text-sm leading-relaxed text-slate-600">
              {event.description || 'No description provided.'}
            </p>
          </section>

          <section className="rounded-xl border border-slate-200 bg-white p-6 shadow-xs">
            <h2 className="mb-4 text-base font-semibold text-slate-900">
              Event Information
            </h2>
            <dl className="grid grid-cols-1 gap-4 sm:grid-cols-2">
              <div>
                <dt className="text-xs font-medium uppercase tracking-wide text-slate-500">
                  Date
                </dt>
                <dd className="mt-1 text-sm font-medium text-slate-900">
                  {formatDate(event.startAtUtc)}
                </dd>
              </div>

              <div>
                <dt className="text-xs font-medium uppercase tracking-wide text-slate-500">
                  Time
                </dt>
                <dd className="mt-1 text-sm font-medium text-slate-900">
                  {formatTimeRange(event.startAtUtc, event.endAtUtc)}
                </dd>
              </div>

              <div>
                <dt className="text-xs font-medium uppercase tracking-wide text-slate-500">
                  Location
                </dt>
                <dd className="mt-1 text-sm text-slate-900">
                  {event.isOnline ? (
                    <div className="space-y-1">
                      <span className="inline-flex rounded-full bg-sky-50 px-2.5 py-0.5 text-xs font-medium text-sky-700">
                        Online Event
                      </span>
                      {event.onlineUrl && (
                        <p className="truncate text-xs text-slate-500">
                          {event.onlineUrl}
                        </p>
                      )}
                    </div>
                  ) : (
                    <span>{locationText || '—'}</span>
                  )}
                </dd>
              </div>

              <div>
                <dt className="text-xs font-medium uppercase tracking-wide text-slate-500">
                  Organizer
                </dt>
                <dd className="mt-1 text-sm text-slate-900">
                  <div className="font-medium">
                    {event.organizer?.fullName || '—'}
                  </div>
                  {event.organizer?.email && (
                    <div className="text-xs text-slate-500">
                      {event.organizer.email}
                    </div>
                  )}
                </dd>
              </div>
            </dl>
          </section>
        </div>

        <aside className="lg:col-span-1">
          <div className="sticky top-20 space-y-5 rounded-xl border border-slate-200 bg-white p-6 shadow-xs">
            <div className="flex items-baseline justify-between border-b border-slate-100 pb-4">
              <span className="text-sm text-slate-500">Registration Fee</span>
              <span className="text-2xl font-bold text-slate-900">
                {formatPrice(event.ticketPrice, event.currency)}
              </span>
            </div>

            <div className="space-y-2">
              <div className="flex items-center justify-between text-sm">
                <span className="text-slate-600">Remaining Capacity</span>
                <span className="font-semibold text-slate-900">
                  {remainingCapacity} / {totalCapacity}
                </span>
              </div>
              <div className="h-2 w-full overflow-hidden rounded-full bg-slate-100">
                <div
                  className={`h-full rounded-full transition-all ${
                    isFull ? 'bg-red-500' : 'bg-blue-600'
                  }`}
                  style={{ width: `${fillPercent}%` }}
                />
              </div>
              <p className="text-xs text-slate-500">
                {registeredCount} registered · {remainingCapacity}{' '}
                {remainingCapacity === 1 ? 'spot' : 'spots'} left
              </p>
            </div>

            {isAlreadyRegistered && (
              <Alert variant="success">
                You are already registered for this event.
              </Alert>
            )}

            {!isAlreadyRegistered && isFull && (
              <Alert variant="warning">
                This event has reached full capacity.
              </Alert>
            )}

            {!isPublished && (
              <Alert variant="info">
                Registration is only available for published events.
              </Alert>
            )}

            <Button
              variant="primary"
              className="w-full"
              disabled={!canRegister}
              onClick={handleRegisterClick}
            >
              {isAlreadyRegistered
                ? 'Already Registered'
                : isFull
                  ? 'Event Full'
                  : 'Register'}
            </Button>
          </div>
        </aside>
      </div>

      <LoginModal
        open={loginModalOpen}
        onClose={() => setLoginModalOpen(false)}
      />
    </div>
  )
}
