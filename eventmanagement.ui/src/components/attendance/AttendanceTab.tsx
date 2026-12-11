import { useCallback, useEffect, useState } from 'react'
import { usePaginatedQuery } from '../../hooks/usePaginatedQuery'
import { useToast } from '../../hooks/useToast'
import { toApiError } from '../../services/api/apiClient'
import { attendanceService } from '../../services/attendance.service'
import {
  AttendanceStatusValues,
  type AttendanceItem,
  type AttendanceQueryParams,
  type AttendanceStatus,
} from '../../types/api.types'
import {
  Alert,
  Avatar,
  Badge,
  Button,
  DataTable,
  Pagination,
  SearchSortBar,
  type BadgeTone,
  type TableColumn,
} from '../ui'

const ATTENDANCE_STATUS_BADGES: Record<
  number,
  { label: string; tone: BadgeTone }
> = {
  [AttendanceStatusValues.CheckedIn]: {
    label: 'Checked In',
    tone: 'success',
  },
  [AttendanceStatusValues.CheckedOut]: {
    label: 'Checked Out',
    tone: 'muted',
  },
}

function formatDateTime(value?: string | null): string {
  if (!value) return '—'
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? '—' : date.toLocaleString()
}

interface AttendanceTabProps {
  eventId: string
  canCheckOut: boolean
  refreshKey: number
  onCheckedOut: (attendance: AttendanceItem) => void
}

export function AttendanceTab({
  eventId,
  canCheckOut,
  refreshKey,
  onCheckedOut,
}: AttendanceTabProps) {
  const { showToast } = useToast()
  const [checkingOutId, setCheckingOutId] = useState<string | null>(null)
  const [rowError, setRowError] = useState<string | null>(null)

  const fetchAttendance = useCallback(
    (query: AttendanceQueryParams, signal: AbortSignal) =>
      attendanceService.getEventAttendance(eventId, query, signal),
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
  } = usePaginatedQuery<AttendanceItem, AttendanceQueryParams>(
    fetchAttendance,
    {
      SortBy: 'CheckedInAtUtc desc',
      IsDescending: true,
      Take: 10,
    },
  )

  useEffect(() => {
    if (refreshKey > 0) {
      refetch()
    }
  }, [refreshKey, refetch])

  const hasFilters = Boolean(query.Search?.trim() || query.Status !== undefined)

  const handleRowCheckOut = async (row: AttendanceItem) => {
    if (!canCheckOut || checkingOutId) return

    setCheckingOutId(row.id)
    setRowError(null)
    try {
      const result = await attendanceService.checkOut({
        eventId,
        registrationId: row.registrationId,
      })
      showToast(
        `Checked out ${result.attendeeFullName} (${result.ticketCode}).`,
        'info',
      )
      onCheckedOut(result)
      refetch()
    } catch (err: unknown) {
      const apiError = toApiError(err)
      setRowError(apiError.message)
    } finally {
      setCheckingOutId(null)
    }
  }

  const handleStatusFilterChange = (value: string) => {
    const parsed = value ? (Number(value) as AttendanceStatus) : undefined
    setFilters({ Status: parsed })
  }

  const clearFilters = () => {
    setFilters({ Search: '', Status: undefined })
  }

  const columns: TableColumn<AttendanceItem>[] = [
    {
      key: 'attendee',
      header: 'Attendee',
      sortKey: 'Registration.User.FullName',
      render: (row) => (
        <div className="flex items-center gap-3">
          <Avatar
            name={row.attendeeFullName}
            email={row.attendeeEmail}
            size="sm"
            tone="neutral"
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
          ATTENDANCE_STATUS_BADGES[row.status] ??
          ATTENDANCE_STATUS_BADGES[AttendanceStatusValues.CheckedIn]
        return (
          <Badge tone={badge.tone} dot className="whitespace-nowrap">
            {badge.label}
          </Badge>
        )
      },
    },
    {
      key: 'checkedInAt',
      header: 'Checked In At',
      sortKey: 'CheckedInAtUtc',
      render: (row) => (
        <span className="whitespace-nowrap text-slate-700">
          {formatDateTime(row.checkedInAtUtc)}
        </span>
      ),
    },
    {
      key: 'checkedOutAt',
      header: 'Checked Out At',
      sortKey: 'CheckedOutAtUtc',
      render: (row) => (
        <span className="whitespace-nowrap text-slate-700">
          {formatDateTime(row.checkedOutAtUtc)}
        </span>
      ),
    },
    {
      key: 'checkedInBy',
      header: 'Checked In By',
      render: (row) => (
        <span className="text-slate-700">{row.checkedInByName || '—'}</span>
      ),
    },
    {
      key: 'notes',
      header: 'Notes',
      render: (row) => (
        <span
          className="block max-w-xs truncate text-slate-600"
          title={row.notes ?? undefined}
        >
          {row.notes || '—'}
        </span>
      ),
    },
    {
      key: 'actions',
      header: 'Actions',
      render: (row) => {
        if (canCheckOut && row.status === AttendanceStatusValues.CheckedIn) {
          return (
            <Button
              variant="secondary"
              size="sm"
              loading={checkingOutId === row.id}
              loadingText="Checking out..."
              disabled={Boolean(checkingOutId)}
              onClick={() => void handleRowCheckOut(row)}
            >
              Check Out
            </Button>
          )
        }

        return <span className="text-xs text-slate-400">—</span>
      },
    },
  ]

  return (
    <div className="space-y-4">
      <SearchSortBar
        variant="toolbar"
        debounceMs={300}
        search={query.Search}
        placeholder="Search attendance by name, email, or ticket code..."
        onSearch={setSearch}
        filters={
          <div className="flex w-full flex-wrap items-center gap-2 sm:w-auto">
            <select
              aria-label="Filter by attendance status"
              value={query.Status !== undefined ? String(query.Status) : ''}
              onChange={(e) => handleStatusFilterChange(e.target.value)}
              className="h-[42px] w-full min-w-[165px] rounded-[10px] border border-slate-200 bg-white px-3 text-sm text-slate-900 transition focus:border-blue-600 focus:outline-none focus:ring-3 focus:ring-blue-600/15 sm:w-auto"
            >
              <option value="">All statuses</option>
              <option value={String(AttendanceStatusValues.CheckedIn)}>
                Checked In
              </option>
              <option value={String(AttendanceStatusValues.CheckedOut)}>
                Checked Out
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
          hasFilters
            ? 'No matching attendance records'
            : 'No attendees checked in yet'
        }
        emptyDescription={
          hasFilters
            ? 'No attendance records matched your search or status filter.'
            : 'Check in confirmed registrants from the Registrants tab.'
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
