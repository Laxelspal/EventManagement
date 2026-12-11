import { useCallback, useState } from 'react'
import { usePaginatedQuery } from '../../hooks/usePaginatedQuery'
import { useToast } from '../../hooks/useToast'
import { toApiError } from '../../services/api/apiClient'
import { attendanceService } from '../../services/attendance.service'
import { registrationsService } from '../../services/registrations.service'
import {
  AttendanceStatusValues,
  RegistrationStatusValues,
  type AttendanceItem,
  type AttendanceStatus,
  type RegistrationItem,
  type RegistrationQueryParams,
  type RegistrationStatus,
} from '../../types/api.types'
import {
  Alert,
  Avatar,
  Badge,
  Button,
  DataTable,
  Icon,
  Pagination,
  SearchSortBar,
  type BadgeTone,
  type TableColumn,
} from '../ui'

const REGISTRATION_STATUS_BADGES: Record<
  number,
  { label: string; tone: BadgeTone }
> = {
  [RegistrationStatusValues.Pending]: {
    label: 'Pending Payment',
    tone: 'warning',
  },
  [RegistrationStatusValues.Confirmed]: {
    label: 'Confirmed',
    tone: 'success',
  },
  [RegistrationStatusValues.Cancelled]: {
    label: 'Cancelled',
    tone: 'danger',
  },
  [RegistrationStatusValues.Waitlisted]: {
    label: 'Waitlisted',
    tone: 'muted',
  },
}

function formatDateTime(value?: string | null): string {
  if (!value) return '—'
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? '—' : date.toLocaleString()
}

function formatPrice(price?: number, currency?: string): string {
  const numeric = Number(price ?? 0)
  if (numeric === 0) return 'Free'
  return `${currency || 'USD'} ${numeric.toFixed(2)}`
}

interface RegistrantsTabProps {
  eventId: string
  canCheckIn: boolean
  attendanceByRegistrationId: ReadonlyMap<string, AttendanceStatus>
  onCheckedIn: (attendance: AttendanceItem) => void
  onCheckedOut: (attendance: AttendanceItem) => void
}

export function RegistrantsTab({
  eventId,
  canCheckIn,
  attendanceByRegistrationId,
  onCheckedIn,
  onCheckedOut,
}: RegistrantsTabProps) {
  const { showToast } = useToast()
  const [submittingAction, setSubmittingAction] = useState<{
    id: string
    type: 'in' | 'out'
  } | null>(null)
  const [rowError, setRowError] = useState<string | null>(null)

  const fetchRegistrations = useCallback(
    (query: RegistrationQueryParams, signal: AbortSignal) =>
      registrationsService.getEventRegistrations(eventId, query, signal),
    [eventId],
  )

  const {
    items,
    totalCount,
    page,
    pageSize,
    totalPages,
    query,
    loading,
    error,
    setSearch,
    setSort,
    setPage,
    setPageSize,
    setFilters,
    refetch,
  } = usePaginatedQuery<RegistrationItem, RegistrationQueryParams>(
    fetchRegistrations,
    {
      SortBy: 'RegisteredAtUtc desc',
      IsDescending: true,
      Take: 10,
    },
  )

  const hasFilters = Boolean(query.Search?.trim() || query.Status !== undefined)

  const handleRowCheckIn = async (row: RegistrationItem) => {
    if (!canCheckIn || submittingAction) return

    setSubmittingAction({ id: row.id, type: 'in' })
    setRowError(null)
    try {
      const result = await attendanceService.checkIn({
        eventId,
        registrationId: row.id,
      })
      showToast(
        `Checked in ${result.attendeeFullName} (${result.ticketCode}).`,
        'success',
      )
      onCheckedIn(result)
    } catch (err: unknown) {
      const apiError = toApiError(err)
      setRowError(apiError.message)
    } finally {
      setSubmittingAction(null)
    }
  }

  const handleRowCheckOut = async (row: RegistrationItem) => {
    if (!canCheckIn || submittingAction) return

    setSubmittingAction({ id: row.id, type: 'out' })
    setRowError(null)
    try {
      const result = await attendanceService.checkOut({
        eventId,
        registrationId: row.id,
      })
      showToast(
        `Checked out ${result.attendeeFullName} (${result.ticketCode}).`,
        'info',
      )
      onCheckedOut(result)
    } catch (err: unknown) {
      const apiError = toApiError(err)
      setRowError(apiError.message)
    } finally {
      setSubmittingAction(null)
    }
  }

  const handleStatusFilterChange = (value: string) => {
    const parsed = value ? (Number(value) as RegistrationStatus) : undefined
    setFilters({ Status: parsed })
  }

  const clearFilters = () => {
    setFilters({ Search: '', Status: undefined })
  }

  const columns: TableColumn<RegistrationItem>[] = [
    {
      key: 'attendee',
      header: 'Attendee',
      sortKey: 'User.FullName',
      render: (row) => (
        <div className="flex items-center gap-3">
          <Avatar
            name={row.attendeeFullName}
            email={row.attendeeEmail}
            size="sm"
            tone="primary"
          />
          <div className="min-w-0 space-y-0.5">
            <div className="truncate font-medium text-ink">
              {row.attendeeFullName || '—'}
            </div>
            <div className="truncate text-xs text-muted">{row.attendeeEmail}</div>
          </div>
        </div>
      ),
    },
    {
      key: 'ticketCode',
      header: 'Ticket Code',
      render: (row) => (
        <span className="inline-flex items-center rounded-md border border-line bg-head px-2 py-0.5 font-mono text-xs font-semibold text-slate-800">
          {row.ticketCode}
        </span>
      ),
    },
    {
      key: 'status',
      header: 'Status',
      sortKey: 'Status',
      render: (row) => {
        const badge =
          REGISTRATION_STATUS_BADGES[row.status] ??
          REGISTRATION_STATUS_BADGES[RegistrationStatusValues.Pending]
        return (
          <Badge tone={badge.tone} dot className="whitespace-nowrap">
            {badge.label}
          </Badge>
        )
      },
    },
    {
      key: 'fee',
      header: 'Fee',
      render: (row) => (
        <span className="whitespace-nowrap font-medium text-slate-900">
          {formatPrice(row.unitPrice, row.currency)}
        </span>
      ),
    },
    {
      key: 'registeredAt',
      header: 'Registered At',
      sortKey: 'RegisteredAtUtc',
      render: (row) => (
        <span className="whitespace-nowrap text-slate-700">
          {formatDateTime(row.registeredAtUtc)}
        </span>
      ),
    },
    {
      key: 'attendance',
      header: 'Attendance',
      render: (row) => {
        const attendanceStatus = attendanceByRegistrationId.get(row.id)

        if (attendanceStatus === AttendanceStatusValues.CheckedOut) {
          return (
            <Badge tone="muted" dot className="whitespace-nowrap">
              Checked Out
            </Badge>
          )
        }

        if (attendanceStatus === AttendanceStatusValues.CheckedIn) {
          return (
            <div className="flex flex-wrap items-center gap-2">
              <Badge tone="success" dot className="whitespace-nowrap">
                Checked In
              </Badge>
              {canCheckIn && (
                <Button
                  variant="secondary"
                  size="sm"
                  loading={
                    submittingAction?.id === row.id &&
                    submittingAction.type === 'out'
                  }
                  loadingText="Checking out..."
                  disabled={Boolean(submittingAction)}
                  onClick={() => void handleRowCheckOut(row)}
                >
                  Check Out
                </Button>
              )}
            </div>
          )
        }

        const isConfirmed = row.status === RegistrationStatusValues.Confirmed
        if (!canCheckIn || !isConfirmed) {
          return <span className="text-xs text-slate-400">—</span>
        }

        return (
          <Button
            variant="secondary"
            size="sm"
            loading={
              submittingAction?.id === row.id && submittingAction.type === 'in'
            }
            loadingText="Checking in..."
            disabled={Boolean(submittingAction)}
            onClick={() => void handleRowCheckIn(row)}
          >
            <Icon name="check" size={14} />
            Check In
          </Button>
        )
      },
    },
  ]

  return (
    <div className="space-y-4">
      <SearchSortBar
        variant="toolbar"
        debounceMs={300}
        search={query.Search}
        placeholder="Search by attendee name, email, or ticket code..."
        onSearch={setSearch}
        filters={
          <div className="flex w-full flex-wrap items-center gap-2 sm:w-auto">
            <select
              aria-label="Filter by registration status"
              value={query.Status !== undefined ? String(query.Status) : ''}
              onChange={(e) => handleStatusFilterChange(e.target.value)}
              className="h-[42px] w-full min-w-[165px] rounded-[10px] border border-slate-200 bg-white px-3 text-sm text-slate-900 transition focus:border-blue-600 focus:outline-none focus:ring-3 focus:ring-blue-600/15 sm:w-auto"
            >
              <option value="">All statuses</option>
              <option value={String(RegistrationStatusValues.Confirmed)}>
                Confirmed
              </option>
              <option value={String(RegistrationStatusValues.Pending)}>
                Pending Payment
              </option>
              <option value={String(RegistrationStatusValues.Cancelled)}>
                Cancelled
              </option>
              <option value={String(RegistrationStatusValues.Waitlisted)}>
                Waitlisted
              </option>
            </select>

            {hasFilters && (
              <Button variant="ghost" size="sm" onClick={clearFilters}>
                Clear filters
              </Button>
            )}
          </div>
        }
      />

      {rowError && (
        <Alert variant="error" onDismiss={() => setRowError(null)}>
          {rowError}
        </Alert>
      )}

      {error && (
        <Alert variant="error">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <span>{error}</span>
            <Button variant="secondary" size="sm" onClick={refetch}>
              Retry
            </Button>
          </div>
        </Alert>
      )}

      <DataTable
        columns={columns}
        rows={items}
        getRowKey={(row) => row.id}
        loading={loading}
        sortBy={query.SortBy}
        isDescending={query.IsDescending}
        onSortChange={setSort}
        emptyTitle={
          hasFilters ? 'No matching registrants' : 'No registrants yet'
        }
        emptyDescription={
          hasFilters
            ? 'No registrations matched your search or status filter.'
            : 'Registrations for this event will appear here once attendees sign up.'
        }
        emptyAction={
          hasFilters ? (
            <Button variant="secondary" onClick={clearFilters}>
              Clear filters
            </Button>
          ) : undefined
        }
        footer={
          totalCount > 0 ? (
            <Pagination
              embedded
              page={page}
              totalPages={totalPages}
              pageSize={pageSize}
              onPageChange={setPage}
              onPageSizeChange={setPageSize}
            />
          ) : undefined
        }
      />
    </div>
  )
}
