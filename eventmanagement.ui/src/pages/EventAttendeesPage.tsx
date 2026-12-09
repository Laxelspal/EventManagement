import { useCallback, useEffect, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { AttendanceTab } from '../components/attendance/AttendanceTab'
import { RegistrantsTab } from '../components/attendance/RegistrantsTab'
import {
  canCheckInEventAttendees,
  canViewEventAttendees,
} from '../components/events/eventPermissions'
import {
  Alert,
  Badge,
  Button,
  EmptyState,
  Icon,
  Spinner,
  type BadgeTone,
} from '../components/ui'
import { useAuth } from '../hooks/useAuth'
import { toApiError } from '../services/api/apiClient'
import { attendanceService } from '../services/attendance.service'
import { eventsService } from '../services/events.service'
import {
  AttendanceStatusValues,
  EventStatusValues,
  type AttendanceItem,
  type AttendanceStatus,
  type EventDetails,
} from '../types/api.types'

type ActiveTab = 'registrants' | 'attendance'

const GUID_REGEX =
  /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i

const EVENT_STATUS_BADGES: Record<number, { label: string; tone: BadgeTone }> = {
  [EventStatusValues.Draft]: { label: 'Draft', tone: 'neutral' },
  [EventStatusValues.Published]: { label: 'Published', tone: 'success' },
  [EventStatusValues.Cancelled]: { label: 'Cancelled', tone: 'danger' },
  [EventStatusValues.Completed]: { label: 'Completed', tone: 'primary' },
}

function formatDateTime(value?: string | null): string {
  if (!value) return '—'
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? '—' : date.toLocaleString()
}

function BackLink({ to }: { to: string }) {
  return (
    <Link
      to={to}
      className="inline-flex items-center gap-1.5 rounded-lg px-2.5 py-1.5 -ml-2.5 text-sm font-medium text-slate-600 transition-colors hover:bg-slate-100 hover:text-slate-900 hover:no-underline"
    >
      <Icon name="arrowLeft" size={16} />
      <span>Back</span>
    </Link>
  )
}

export function EventAttendeesPage() {
  const { id } = useParams<{ id: string }>()
  const { user } = useAuth()

  const [event, setEvent] = useState<EventDetails | null>(null)
  const [notFound, setNotFound] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [reloadKey, setReloadKey] = useState(0)
  const [resolvedKey, setResolvedKey] = useState<string | null>(null)

  const [activeTab, setActiveTab] = useState<ActiveTab>('registrants')
  const [attendanceRefreshKey, setAttendanceRefreshKey] = useState(0)
  const [attendedCount, setAttendedCount] = useState(0)
  const [checkedOutCount, setCheckedOutCount] = useState(0)
  const [attendanceByRegistrationId, setAttendanceByRegistrationId] = useState<
    Map<string, AttendanceStatus>
  >(() => new Map())

  const isValidId = Boolean(id && GUID_REGEX.test(id))
  const requestKey = `${id ?? ''}:${user?.id ?? 'anon'}:${reloadKey}`
  const hasCurrentEventLoaded = Boolean(event && event.id === id)
  const loading = isValidId && !hasCurrentEventLoaded && resolvedKey !== requestKey

  useEffect(() => {
    if (!id || !isValidId) return

    const controller = new AbortController()

    const loadEvent = async () => {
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

    void loadEvent()
    return () => controller.abort()
  }, [id, isValidId, requestKey])

  const manageableEvent = event
    ? {
        id: event.id,
        organizerId: event.organizer?.id,
        status: event.status,
      }
    : null

  const canView = Boolean(
    manageableEvent && canViewEventAttendees(user, manageableEvent),
  )
  const canCheckIn = Boolean(
    manageableEvent && canCheckInEventAttendees(user, manageableEvent),
  )

  useEffect(() => {
    if (!event?.id || !canView) return

    const controller = new AbortController()

    const loadAttendanceSummary = async () => {
      try {
        const result = await attendanceService.getEventAttendance(
          event.id!,
          { Skip: 0, Take: 100 },
          controller.signal,
        )
        if (controller.signal.aborted) return

        const items = result.items ?? []
        const total = Number(result.totalCount ?? 0)
        const nextMap = new Map<string, AttendanceStatus>()
        let outCount = 0

        for (const item of items) {
          nextMap.set(item.registrationId, item.status)
          if (item.status === AttendanceStatusValues.CheckedOut) {
            outCount += 1
          }
        }

        if (total > items.length) {
          const checkedOutRes = await attendanceService.getEventAttendance(
            event.id!,
            { Status: AttendanceStatusValues.CheckedOut, Skip: 0, Take: 1 },
            controller.signal,
          )
          if (controller.signal.aborted) return
          outCount = Number(checkedOutRes.totalCount ?? outCount)
        }

        setAttendedCount(total)
        setCheckedOutCount(outCount)
        setAttendanceByRegistrationId(nextMap)
      } catch (err: unknown) {
        const apiError = toApiError(err)
        if (apiError.isCanceled || controller.signal.aborted) return
      }
    }

    void loadAttendanceSummary()
    return () => controller.abort()
  }, [event?.id, canView, attendanceRefreshKey])

  const handleCheckedIn = useCallback((attendance: AttendanceItem) => {
    setAttendanceByRegistrationId((prev) => {
      const next = new Map(prev)
      next.set(attendance.registrationId, AttendanceStatusValues.CheckedIn)
      return next
    })
    setAttendedCount((prev) => prev + 1)
    setAttendanceRefreshKey((prev) => prev + 1)
  }, [])

  const handleCheckedOut = useCallback((attendance: AttendanceItem) => {
    setAttendanceByRegistrationId((prev) => {
      const next = new Map(prev)
      next.set(attendance.registrationId, AttendanceStatusValues.CheckedOut)
      return next
    })
    setCheckedOutCount((prev) => prev + 1)
    setAttendanceRefreshKey((prev) => prev + 1)
  }, [])

  if (loading) {
    return (
      <div className="rounded-2xl border border-line bg-surface p-10 shadow-xs">
        <Spinner centered size="lg" label="Loading event attendees..." />
      </div>
    )
  }

  if (!isValidId || notFound) {
    return (
      <div className="space-y-5">
        <BackLink to="/events" />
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

  if (error || !event || !event.id) {
    return (
      <div className="space-y-5">
        <BackLink to="/events" />
        <Alert variant="error">
          {error ?? 'Unable to load event details.'}
        </Alert>
        <div>
          <Button
            variant="secondary"
            onClick={() => setReloadKey((prev) => prev + 1)}
          >
            Retry
          </Button>
        </div>
      </div>
    )
  }

  if (!canView) {
    return (
      <div className="space-y-5">
        <BackLink to={`/events/${event.id}`} />
        <EmptyState
          title="Access Denied"
          description="Only admins or the organizer of this event can view registrants and manage check-in."
          action={
            <Link to={`/events/${event.id}`} className="mt-2">
              <Button variant="primary">Return to Event Details</Button>
            </Link>
          }
        />
      </div>
    )
  }

  const totalCapacity = Number(event.capacity ?? 0)
  const registeredCount = Number(event.registeredCount ?? 0)
  const capacityFillPercent =
    totalCapacity > 0
      ? Math.min(100, Math.round((registeredCount / totalCapacity) * 100))
      : 0
  const currentlyCheckedInCount = Math.max(0, attendedCount - checkedOutCount)
  const attendanceRate =
    registeredCount > 0
      ? Math.min(100, Math.round((attendedCount / registeredCount) * 100))
      : 0

  const statusBadge =
    EVENT_STATUS_BADGES[event.status ?? EventStatusValues.Draft] ??
    EVENT_STATUS_BADGES[EventStatusValues.Draft]

  const locationSummary = event.isOnline
    ? 'Online Event'
    : [event.venueName, event.city].filter(Boolean).join(', ')

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <BackLink to={`/events/${event.id}`} />
        <Badge tone={statusBadge.tone} dot>
          {statusBadge.label}
        </Badge>
      </div>

      <header className="space-y-1">
        <h1 className="text-xl font-semibold tracking-tight text-ink sm:text-2xl">
          Attendees &amp; Check-In
        </h1>
        <p className="flex flex-wrap items-center gap-x-2 gap-y-1 text-sm text-muted">
          <span className="font-medium text-ink">{event.title}</span>
          <span aria-hidden="true" className="text-slate-300">
            ·
          </span>
          <span>{formatDateTime(event.startAtUtc)}</span>
          {locationSummary && (
            <>
              <span aria-hidden="true" className="text-slate-300">
                ·
              </span>
              <span>{locationSummary}</span>
            </>
          )}
        </p>
      </header>

      <section
        aria-label="Attendance summary"
        className="grid grid-cols-1 gap-4 sm:grid-cols-3"
      >
        <div className="flex flex-col items-center justify-center rounded-2xl border border-primary/20 bg-primary-soft/75 p-5 text-center shadow-xs transition-shadow hover:shadow-sm">
          <div className="text-sm font-medium text-primary">
            Active Registrations
          </div>
          <div className="mt-2 text-3xl font-bold tracking-tight text-primary tabular-nums">
            {registeredCount}
          </div>
          <div className="mt-1 text-xs font-medium text-primary/80">
            of {totalCapacity} capacity
          </div>
          <div
            aria-hidden="true"
            className="mt-3 h-1.5 w-full max-w-[180px] overflow-hidden rounded-full bg-primary/15"
          >
            <div
              className="h-full rounded-full bg-primary transition-all"
              style={{ width: `${capacityFillPercent}%` }}
            />
          </div>
        </div>

        <div className="flex flex-col items-center justify-center rounded-2xl border border-line bg-surface p-5 text-center shadow-xs transition-shadow hover:shadow-sm">
          <div className="text-sm font-medium text-muted">Attended</div>
          <div className="mt-2 text-3xl font-bold tracking-tight text-ok tabular-nums">
            {attendedCount}
          </div>
          <div className="mt-1.5 inline-flex items-center gap-2 rounded-full bg-head px-3 py-0.5 text-xs font-medium text-slate-600">
            <span>{currentlyCheckedInCount} in</span>
            <span aria-hidden="true" className="text-slate-300">
              ·
            </span>
            <span>{checkedOutCount} out</span>
          </div>
        </div>

        <div className="flex flex-col items-center justify-center rounded-2xl border border-line bg-surface p-5 text-center shadow-xs transition-shadow hover:shadow-sm">
          <div className="text-sm font-medium text-muted">Attendance Rate</div>
          <div className="mt-2 text-3xl font-bold tracking-tight text-ink tabular-nums">
            {attendanceRate}%
          </div>
          <div className="mt-1 text-xs font-medium text-muted">
            of registered attendees
          </div>
          <div
            aria-hidden="true"
            className="mt-3 h-1.5 w-full max-w-[180px] overflow-hidden rounded-full bg-head"
          >
            <div
              className="h-full rounded-full bg-ok transition-all"
              style={{ width: `${attendanceRate}%` }}
            />
          </div>
        </div>
      </section>

      {!canCheckIn && (
        <Alert variant="warning">
          Check-in and check-out are disabled because this event has been
          cancelled. Historical registrations and attendance records remain
          visible below.
        </Alert>
      )}

      <div className="space-y-4">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div
            role="tablist"
            aria-label="Attendee views"
            className="inline-flex flex-wrap items-center gap-1 rounded-xl border border-line bg-head p-1"
          >
            <button
              type="button"
              role="tab"
              aria-selected={activeTab === 'registrants'}
              onClick={() => setActiveTab('registrants')}
              className={`inline-flex items-center gap-2 rounded-lg px-4 py-2 text-sm font-medium transition-all ${
                activeTab === 'registrants'
                  ? 'bg-surface text-primary shadow-xs ring-1 ring-line/60'
                  : 'bg-transparent text-slate-600 hover:text-ink'
              }`}
            >
              <span>Registrants</span>
              <span
                className={`rounded-full px-2 py-0.5 text-xs font-semibold tabular-nums ${
                  activeTab === 'registrants'
                    ? 'bg-primary-soft text-primary'
                    : 'bg-surface/80 text-muted'
                }`}
              >
                {registeredCount}
              </span>
            </button>

            <button
              type="button"
              role="tab"
              aria-selected={activeTab === 'attendance'}
              onClick={() => setActiveTab('attendance')}
              className={`inline-flex items-center gap-2 rounded-lg px-4 py-2 text-sm font-medium transition-all ${
                activeTab === 'attendance'
                  ? 'bg-surface text-primary shadow-xs ring-1 ring-line/60'
                  : 'bg-transparent text-slate-600 hover:text-ink'
              }`}
            >
              <span>Attendance Log</span>
              <span
                className={`rounded-full px-2 py-0.5 text-xs font-semibold tabular-nums ${
                  activeTab === 'attendance'
                    ? 'bg-primary-soft text-primary'
                    : 'bg-surface/80 text-muted'
                }`}
              >
                {attendedCount}
              </span>
            </button>
          </div>
        </div>

        {activeTab === 'registrants' ? (
          <RegistrantsTab
            eventId={event.id}
            canCheckIn={canCheckIn}
            attendanceByRegistrationId={attendanceByRegistrationId}
            onCheckedIn={handleCheckedIn}
            onCheckedOut={handleCheckedOut}
          />
        ) : (
          <AttendanceTab
            eventId={event.id}
            canCheckOut={canCheckIn}
            refreshKey={attendanceRefreshKey}
            onCheckedOut={handleCheckedOut}
          />
        )}
      </div>
    </div>
  )
}
