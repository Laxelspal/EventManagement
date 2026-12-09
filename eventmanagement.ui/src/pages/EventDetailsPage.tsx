import { useEffect, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { DEFAULT_EVENT_IMAGE } from '../assets/defaultImages'
import { LoginModal } from '../components/auth/LoginModal'
import { RegisterModal } from '../components/auth/RegisterModal'
import { AddEventModal } from '../components/events/AddEventModal'
import { CancelEventModal } from '../components/events/CancelEventModal'
import { ChangeEventStatusModal } from '../components/events/ChangeEventStatusModal'
import { DeleteEventModal } from '../components/events/DeleteEventModal'
import {
  canCancelEvent,
  canChangeEventStatus,
  canDeleteEvent,
  canEditEvent,
  canViewEventAttendees,
} from '../components/events/eventPermissions'
import {
  PaymentModal,
  type PayableRegistrationSummary,
} from '../components/payments/PaymentModal'
import {
  CancelRegistrationModal,
  type CancellableRegistrationSummary,
} from '../components/registrations/CancelRegistrationModal'
import { Alert, Button, EmptyState, Icon, Spinner } from '../components/ui'
import { useAuth } from '../hooks/useAuth'
import { clearEventsInfiniteCache } from '../hooks/useInfiniteEvents'
import { useToast } from '../hooks/useToast'
import { toApiError } from '../services/api/apiClient'
import {
  eventsService,
  hasEventOnlineUrl,
  resolveEventImageUrl,
} from '../services/events.service'
import { registrationsService } from '../services/registrations.service'
import {
  EventStatusValues,
  RegistrationStatusValues,
  type EventDetails,
} from '../types/api.types'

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

function formatDateTime(value?: string | null): string {
  if (!value) return '—'
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? '—' : date.toLocaleString()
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

const TEXT_ACTION_CLASS =
  'inline-flex items-center justify-center gap-1.5 rounded-lg border-0 bg-transparent px-2.5 py-1.5 text-sm font-medium shadow-none transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary'

function BackToEventsLink() {
  return (
    <Link
      to="/events"
      className="inline-flex items-center gap-1.5 rounded-lg px-2 py-1.5 -ml-2 text-sm font-medium text-slate-600 transition-colors hover:bg-slate-100 hover:text-slate-900 hover:no-underline"
    >
      <Icon name="arrowLeft" size={16} />
      <span>Back</span>
    </Link>
  )
}

export function EventDetailsPage() {
  const { id } = useParams<{ id: string }>()
  const navigate = useNavigate()
  const { isAuthenticated, user } = useAuth()
  const { showToast } = useToast()

  const [event, setEvent] = useState<EventDetails | null>(null)
  const [referenceTimeMs, setReferenceTimeMs] = useState<number>(0)
  const [notFound, setNotFound] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [reloadKey, setReloadKey] = useState(0)
  const [resolvedKey, setResolvedKey] = useState<string | null>(null)

  const [loginModalOpen, setLoginModalOpen] = useState(false)
  const [registerAccountModalOpen, setRegisterAccountModalOpen] = useState(false)
  const [registering, setRegistering] = useState(false)
  const [registrationError, setRegistrationError] = useState<string | null>(null)

  const [payableRegistration, setPayableRegistration] =
    useState<PayableRegistrationSummary | null>(null)
  const [cancellableRegistration, setCancellableRegistration] =
    useState<CancellableRegistrationSummary | null>(null)

  const [editModalOpen, setEditModalOpen] = useState(false)
  const [statusModalOpen, setStatusModalOpen] = useState(false)
  const [cancelModalOpen, setCancelModalOpen] = useState(false)
  const [deleteModalOpen, setDeleteModalOpen] = useState(false)
  const [failedCoverUrls, setFailedCoverUrls] = useState<string[]>([])

  const isValidId = Boolean(id && GUID_REGEX.test(id))
  const requestKey = `${id ?? ''}:${user?.id ?? 'anon'}:${reloadKey}`
  const hasCurrentEventLoaded = Boolean(event && event.id === id)
  const loading = isValidId && !hasCurrentEventLoaded && resolvedKey !== requestKey

  useEffect(() => {
    if (!id || !isValidId) return

    const controller = new AbortController()

    const fetchEvent = async () => {
      try {
        const data = await eventsService.getById(id, controller.signal)
        if (!controller.signal.aborted) {
          setEvent(data)
          setReferenceTimeMs(Date.now())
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

  const triggerReload = () => {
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
      <div className="space-y-5">
        <BackToEventsLink />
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
      <div className="space-y-5">
        <BackToEventsLink />
        <Alert variant="error">
          {error ?? 'Unable to load event details.'}
        </Alert>
        <div>
          <Button variant="secondary" onClick={triggerReload}>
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

  const startMs = event.startAtUtc ? new Date(event.startAtUtc).getTime() : NaN
  const regStartMs = event.registrationStartAtUtc
    ? new Date(event.registrationStartAtUtc).getTime()
    : NaN
  const regEndMs = event.registrationEndAtUtc
    ? new Date(event.registrationEndAtUtc).getTime()
    : NaN

  const hasEventStarted =
    referenceTimeMs > 0 && !Number.isNaN(startMs) && referenceTimeMs >= startMs
  const isBeforeRegistrationStart =
    referenceTimeMs > 0 && !Number.isNaN(regStartMs) && referenceTimeMs < regStartMs
  const isAfterRegistrationEnd =
    referenceTimeMs > 0 && !Number.isNaN(regEndMs) && referenceTimeMs > regEndMs
  const isRegistrationWindowClosed =
    hasEventStarted || isBeforeRegistrationStart || isAfterRegistrationEnd

  const activeRegistration = event.currentUserRegistration ?? null
  const isAlreadyRegistered =
    Boolean(event.isCurrentUserRegistered) || Boolean(activeRegistration)
  const isPendingPayment =
    activeRegistration?.status === RegistrationStatusValues.Pending &&
    Number(activeRegistration.unitPrice) > 0

  const isPublished = event.status === EventStatusValues.Published
  const isFull = remainingCapacity <= 0
  const canRegister =
    isPublished && !isFull && !isAlreadyRegistered && !isRegistrationWindowClosed

  const statusBadge =
    STATUS_BADGES[event.status ?? EventStatusValues.Draft] ??
    STATUS_BADGES[EventStatusValues.Draft]

  const locationText = [event.venueName, event.address, event.city]
    .filter(Boolean)
    .join(', ')

  const uploadedCoverSrc = resolveEventImageUrl(event.imageUrl)
  const defaultCoverSrc = hasEventOnlineUrl(event) ? DEFAULT_EVENT_IMAGE : null
  const coverImageSrc =
    uploadedCoverSrc && !failedCoverUrls.includes(uploadedCoverSrc)
      ? uploadedCoverSrc
      : defaultCoverSrc && !failedCoverUrls.includes(defaultCoverSrc)
        ? defaultCoverSrc
        : null
  const coverPlaceholderLetter =
    (event.title?.trim() || 'E').charAt(0).toUpperCase() || 'E'

  const handleCoverImageError = (failedSrc: string) => {
    setFailedCoverUrls((prev) =>
      prev.includes(failedSrc) ? prev : [...prev, failedSrc],
    )
  }

  const activeUser = isAuthenticated ? user : null
  const manageableEvent = {
    id: event.id,
    organizerId: event.organizer?.id,
    status: event.status,
  }
  const allowViewAttendees = canViewEventAttendees(activeUser, manageableEvent)
  const allowEdit = canEditEvent(activeUser, manageableEvent)
  const allowChangeStatus = canChangeEventStatus(activeUser, manageableEvent)
  const allowCancel = canCancelEvent(activeUser, manageableEvent)
  const allowDelete = canDeleteEvent(activeUser, manageableEvent)
  const hasManagementActions =
    allowViewAttendees ||
    allowEdit ||
    allowChangeStatus ||
    allowCancel ||
    allowDelete

  const handleRegisterClick = async () => {
    if (!canRegister || registering || !event.id) return

    if (!isAuthenticated) {
      setRegistrationError(null)
      setLoginModalOpen(true)
      return
    }

    setRegistering(true)
    setRegistrationError(null)

    try {
      const created = await registrationsService.create({ eventId: event.id })
      triggerReload()

      if (
        created.status === RegistrationStatusValues.Pending &&
        Number(created.unitPrice) > 0
      ) {
        showToast(
          'Seat reserved! Complete payment to confirm your ticket.',
          'info',
        )
        setPayableRegistration({
          registrationId: created.id,
          eventTitle: created.eventTitle || event.title || 'Event',
          ticketCode: created.ticketCode,
          amount: Number(created.unitPrice),
          currency: created.currency || event.currency || 'USD',
        })
      } else {
        showToast(
          `Registration confirmed! Ticket code: ${created.ticketCode}`,
          'success',
        )
      }
    } catch (err: unknown) {
      const apiErr = toApiError(err)
      setRegistrationError(apiErr.message)
      if (apiErr.statusCode === 409) {
        triggerReload()
      }
    } finally {
      setRegistering(false)
    }
  }

  const openPaymentForActiveRegistration = () => {
    if (!activeRegistration) return
    setPayableRegistration({
      registrationId: activeRegistration.id,
      eventTitle: event.title || 'Event',
      ticketCode: activeRegistration.ticketCode,
      amount: Number(activeRegistration.unitPrice),
      currency: event.currency || 'USD',
    })
  }

  const openCancelForActiveRegistration = () => {
    if (!activeRegistration) return
    setCancellableRegistration({
      registrationId: activeRegistration.id,
      eventTitle: event.title || 'Event',
      ticketCode: activeRegistration.ticketCode,
      unitPrice: Number(activeRegistration.unitPrice),
      status: activeRegistration.status,
    })
  }

  let registerButtonLabel = 'Register'
  if (isAlreadyRegistered) {
    registerButtonLabel = isPendingPayment
      ? 'Payment Pending'
      : 'Already Registered'
  } else if (isFull) {
    registerButtonLabel = 'Event Full'
  } else if (isBeforeRegistrationStart) {
    registerButtonLabel = 'Registration Not Open'
  } else if (isAfterRegistrationEnd || hasEventStarted) {
    registerButtonLabel = 'Registration Closed'
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <BackToEventsLink />
        <div className="flex flex-wrap items-center gap-2">
          {event.category?.name && (
            <span className="inline-flex rounded-full bg-slate-100 px-3 py-1 text-xs font-medium text-slate-700">
              {event.category.name}
            </span>
          )}
          <span
            className={`inline-flex rounded-full px-3 py-1 text-xs font-medium ${statusBadge.className}`}
          >
            {statusBadge.label}
          </span>
        </div>
      </div>

      <div className="flex flex-wrap items-center justify-between gap-4">
        <h1 className="text-2xl font-semibold tracking-tight text-slate-900 sm:text-3xl">
          {event.title}
        </h1>
        {hasManagementActions && (
          <div
            className="flex flex-wrap items-center gap-1.5"
            role="group"
            aria-label="Event management actions"
          >
            {allowViewAttendees && event.id && (
              <Link
                to={`/events/${event.id}/attendees`}
                className={`${TEXT_ACTION_CLASS} text-primary hover:bg-primary-soft/60 hover:no-underline`}
              >
                Attendees &amp; Check-In
              </Link>
            )}
            {allowEdit && (
              <button
                type="button"
                className={`${TEXT_ACTION_CLASS} text-slate-700 hover:bg-slate-100 hover:text-slate-900`}
                onClick={() => setEditModalOpen(true)}
              >
                Edit
              </button>
            )}
            {allowChangeStatus && (
              <button
                type="button"
                className={`${TEXT_ACTION_CLASS} text-slate-700 hover:bg-slate-100 hover:text-slate-900`}
                onClick={() => setStatusModalOpen(true)}
              >
                Change Status
              </button>
            )}
            {allowCancel && (
              <button
                type="button"
                className={`${TEXT_ACTION_CLASS} text-amber-700 hover:bg-amber-50 hover:text-amber-800`}
                onClick={() => setCancelModalOpen(true)}
              >
                Cancel
              </button>
            )}
            {allowDelete && (
              <button
                type="button"
                className={`${TEXT_ACTION_CLASS} text-red-600 hover:bg-red-50 hover:text-red-700`}
                onClick={() => setDeleteModalOpen(true)}
              >
                Delete
              </button>
            )}
          </div>
        )}
      </div>

      <div className="grid grid-cols-1 gap-6 lg:grid-cols-3 lg:gap-8">
        <div className="space-y-6 lg:col-span-2">
          <div className="overflow-hidden rounded-xl border border-slate-200 bg-white shadow-xs">
            {coverImageSrc ? (
              <img
                src={coverImageSrc}
                alt={event.title ?? 'Event cover'}
                onError={() => handleCoverImageError(coverImageSrc)}
                className="max-h-96 w-full object-cover"
              />
            ) : (
              <div
                aria-hidden="true"
                className="flex h-56 w-full select-none flex-col items-center justify-center gap-2 bg-gradient-to-br from-slate-100 to-blue-50/70 text-slate-400 sm:h-64"
              >
                <span className="text-5xl font-semibold text-slate-400">
                  {coverPlaceholderLetter}
                </span>
                <span className="text-xs font-medium text-slate-400">
                  No event image available
                </span>
              </div>
            )}
          </div>

          <section className="rounded-xl border border-slate-200 bg-white p-6 shadow-xs sm:p-7">
            <h2 className="mb-4 text-lg font-semibold text-slate-900">
              About This Event
            </h2>
            <p className="whitespace-pre-line text-sm leading-relaxed text-slate-600">
              {event.description || 'No description provided.'}
            </p>
          </section>

          <section className="rounded-xl border border-slate-200 bg-white p-6 shadow-xs sm:p-7">
            <h2 className="mb-5 text-lg font-semibold text-slate-900">
              Event Information
            </h2>
            <dl className="grid grid-cols-1 gap-x-6 gap-y-5 sm:grid-cols-2">
              <div>
                <dt className="text-sm font-medium text-slate-500">
                  Date
                </dt>
                <dd className="mt-1.5 text-[15px] font-medium text-slate-900">
                  {formatDate(event.startAtUtc)}
                </dd>
              </div>

              <div>
                <dt className="text-sm font-medium text-slate-500">
                  Time
                </dt>
                <dd className="mt-1.5 text-[15px] font-medium text-slate-900">
                  {formatTimeRange(event.startAtUtc, event.endAtUtc)}
                </dd>
              </div>

              <div>
                <dt className="text-sm font-medium text-slate-500">
                  Location
                </dt>
                <dd className="mt-1.5 text-[15px] text-slate-900">
                  {event.isOnline ? (
                    <div className="space-y-1.5">
                      <span className="inline-flex rounded-full bg-sky-50 px-2.5 py-0.5 text-xs font-medium text-sky-700">
                        Online Event
                      </span>
                      {event.onlineUrl && (
                        <p className="truncate text-sm text-slate-500">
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
                <dt className="text-sm font-medium text-slate-500">
                  Organizer
                </dt>
                <dd className="mt-1.5 text-[15px] text-slate-900">
                  <div className="font-medium">
                    {event.organizer?.fullName || '—'}
                  </div>
                  {event.organizer?.email && (
                    <div className="mt-0.5 text-sm text-slate-500">
                      {event.organizer.email}
                    </div>
                  )}
                </dd>
              </div>

              {(event.registrationStartAtUtc || event.registrationEndAtUtc) && (
                <div className="sm:col-span-2">
                  <dt className="text-sm font-medium text-slate-500">
                    Registration Window
                  </dt>
                  <dd className="mt-1.5 text-[15px] text-slate-900">
                    {formatDateTime(event.registrationStartAtUtc)} –{' '}
                    {formatDateTime(event.registrationEndAtUtc)}
                  </dd>
                </div>
              )}
            </dl>
          </section>
        </div>

        <aside className="lg:col-span-1">
          <div className="sticky top-20 space-y-6 rounded-xl border border-slate-200 bg-white p-6 shadow-xs">
            <div className="flex items-baseline justify-between border-b border-slate-100 pb-5">
              <span className="text-sm font-medium text-slate-500">Registration Fee</span>
              <span className="text-2xl font-bold text-slate-900">
                {formatPrice(event.ticketPrice, event.currency)}
              </span>
            </div>

            <div className="space-y-2.5">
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

            {registrationError && (
              <Alert
                variant="error"
                onDismiss={() => setRegistrationError(null)}
              >
                {registrationError}
              </Alert>
            )}

            {isAlreadyRegistered && !isPendingPayment && (
              <div className="space-y-4">
                <Alert variant="success">
                  You are already registered for this event.
                  {activeRegistration?.ticketCode && (
                    <div className="mt-1 font-mono text-xs font-semibold">
                      Ticket: {activeRegistration.ticketCode}
                    </div>
                  )}
                </Alert>
                <div className="flex flex-col gap-2.5">
                  <Link
                    to="/my-registrations"
                    className="inline-flex w-full items-center justify-center gap-1.5 rounded-lg bg-primary px-3.5 py-2 text-sm font-medium text-surface transition-opacity hover:opacity-90 hover:no-underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
                  >
                    View Registration
                  </Link>
                  {activeRegistration && !hasEventStarted && (
                    <Button
                      variant="secondary"
                      size="md"
                      className="w-full border-red-200 bg-red-50 text-red-700 hover:enabled:border-red-300 hover:enabled:bg-red-100"
                      onClick={openCancelForActiveRegistration}
                    >
                      Cancel Registration
                    </Button>
                  )}
                </div>
              </div>
            )}

            {isAlreadyRegistered && isPendingPayment && activeRegistration && (
              <div className="space-y-4">
                <Alert variant="warning">
                  Your seat is reserved, awaiting payment to confirm.
                  <div className="mt-1 font-mono text-xs font-semibold">
                    Ticket: {activeRegistration.ticketCode}
                  </div>
                </Alert>
                <div className="flex flex-col gap-2.5">
                  <Button
                    variant="primary"
                    size="md"
                    className="w-full"
                    onClick={openPaymentForActiveRegistration}
                  >
                    Complete Payment
                  </Button>
                  {!hasEventStarted && (
                    <Button
                      variant="secondary"
                      size="md"
                      className="w-full border-red-200 bg-red-50 text-red-700 hover:enabled:border-red-300 hover:enabled:bg-red-100"
                      onClick={openCancelForActiveRegistration}
                    >
                      Cancel Registration
                    </Button>
                  )}
                </div>
              </div>
            )}

            {!isAlreadyRegistered && isFull && (
              <Alert variant="warning">
                This event has reached full capacity.
              </Alert>
            )}

            {!isAlreadyRegistered && !isPublished && (
              <Alert variant="info">
                Registration is only available for published events.
              </Alert>
            )}

            {!isAlreadyRegistered && isPublished && isBeforeRegistrationStart && (
              <Alert variant="info">
                Registration opens on{' '}
                {formatDateTime(event.registrationStartAtUtc)}.
              </Alert>
            )}

            {!isAlreadyRegistered &&
              isPublished &&
              !isBeforeRegistrationStart &&
              (isAfterRegistrationEnd || hasEventStarted) && (
                <Alert variant="warning">
                  Registration for this event has closed.
                </Alert>
              )}

            {(!isAlreadyRegistered || !activeRegistration) && (
              <Button
                variant="primary"
                className="w-full"
                disabled={!canRegister || registering}
                loading={registering}
                loadingText="Registering..."
                onClick={() => void handleRegisterClick()}
              >
                {registerButtonLabel}
              </Button>
            )}

            {!isAuthenticated && canRegister && (
              <p className="m-0 text-center text-xs text-slate-500">
                Have no account?{' '}
                <button
                  type="button"
                  onClick={() => setRegisterAccountModalOpen(true)}
                  className="cursor-pointer bg-transparent p-0 font-medium text-blue-600 hover:underline"
                >
                  Create one
                </button>{' '}
                to register.
              </p>
            )}
          </div>
        </aside>
      </div>

      <LoginModal
        open={loginModalOpen}
        onClose={() => setLoginModalOpen(false)}
      />

      <RegisterModal
        open={registerAccountModalOpen}
        onClose={() => setRegisterAccountModalOpen(false)}
      />

      <PaymentModal
        open={Boolean(payableRegistration)}
        registration={payableRegistration}
        onClose={() => setPayableRegistration(null)}
        onPaymentSucceeded={() => {
          setPayableRegistration(null)
          triggerReload()
        }}
        onPaymentFailed={() => {
          triggerReload()
        }}
      />

      <CancelRegistrationModal
        open={Boolean(cancellableRegistration)}
        registration={cancellableRegistration}
        onClose={() => setCancellableRegistration(null)}
        onCancelled={() => {
          setCancellableRegistration(null)
          triggerReload()
        }}
      />

      {allowEdit && (
        <AddEventModal
          open={editModalOpen}
          eventId={editModalOpen ? (event.id ?? null) : null}
          onClose={() => setEditModalOpen(false)}
          onSaved={(updated) => {
            setEvent(updated)
            clearEventsInfiniteCache()
            triggerReload()
          }}
        />
      )}

      {allowChangeStatus && (
        <ChangeEventStatusModal
          open={statusModalOpen}
          event={event}
          onClose={() => setStatusModalOpen(false)}
          onStatusChanged={(updated) => {
            setStatusModalOpen(false)
            setEvent(updated)
            clearEventsInfiniteCache()
            triggerReload()
          }}
        />
      )}

      {allowCancel && (
        <CancelEventModal
          open={cancelModalOpen}
          event={event}
          onClose={() => setCancelModalOpen(false)}
          onCancelled={() => {
            setCancelModalOpen(false)
            clearEventsInfiniteCache()
            triggerReload()
          }}
        />
      )}

      {allowDelete && (
        <DeleteEventModal
          open={deleteModalOpen}
          event={event}
          onClose={() => setDeleteModalOpen(false)}
          onDeleted={() => {
            setDeleteModalOpen(false)
            clearEventsInfiniteCache()
            navigate('/events', { replace: true })
          }}
        />
      )}
    </div>
  )
}
