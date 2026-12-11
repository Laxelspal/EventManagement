import { useCallback, useState } from 'react'
import { Link } from 'react-router-dom'
import {
  PaymentModal,
  type PayableRegistrationSummary,
} from '../components/payments/PaymentModal'
import {
  CancelRegistrationModal,
  type CancellableRegistrationSummary,
} from '../components/registrations/CancelRegistrationModal'
import {
  Alert,
  Badge,
  Button,
  DataTable,
  Pagination,
  SearchSortBar,
  type BadgeTone,
  type TableColumn,
} from '../components/ui'
import { usePaginatedQuery } from '../hooks/usePaginatedQuery'
import { registrationsService } from '../services/registrations.service'
import {
  RegistrationStatusValues,
  type RegistrationItem,
  type RegistrationQueryParams,
} from '../types/api.types'

const STATUS_BADGES: Record<number, { label: string; tone: BadgeTone }> = {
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

export function MyRegistrationsPage() {
  const [payable, setPayable] = useState<PayableRegistrationSummary | null>(null)
  const [cancellable, setCancellable] =
    useState<CancellableRegistrationSummary | null>(null)

  const fetchMyRegistrations = useCallback(
    (query: RegistrationQueryParams, signal: AbortSignal) =>
      registrationsService.getMyRegistrations(query, signal),
    [],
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
    refetch,
  } = usePaginatedQuery<RegistrationItem, RegistrationQueryParams>(
    fetchMyRegistrations,
    {
      SortBy: 'RegisteredAtUtc desc',
      IsDescending: true,
      Take: 10,
    },
  )

  const hasSearch = Boolean(query.Search?.trim())

  const columns: TableColumn<RegistrationItem>[] = [
    {
      key: 'event',
      header: 'Event',
      render: (row) => (
        <div className="space-y-0.5">
          <Link
            to={`/events/${row.eventId}`}
            className="font-medium text-slate-900 hover:text-blue-600 hover:underline"
          >
            {row.eventTitle}
          </Link>
          <div className="text-xs text-slate-500">
            {row.isOnline
              ? 'Online'
              : [row.venueName, row.city].filter(Boolean).join(', ')}
          </div>
        </div>
      ),
    },
    {
      key: 'ticketCode',
      header: 'Ticket Code',
      render: (row) => (
        <span className="font-mono text-xs font-semibold text-slate-800">
          {row.ticketCode}
        </span>
      ),
    },
    {
      key: 'eventStart',
      header: 'Event Starts',
      sortKey: 'Event.StartAtUtc',
      render: (row) => (
        <span className="whitespace-nowrap text-slate-700">
          {formatDateTime(row.eventStartAtUtc)}
        </span>
      ),
    },
    {
      key: 'price',
      header: 'Fee',
      render: (row) => (
        <span className="whitespace-nowrap font-medium text-slate-900">
          {formatPrice(row.unitPrice, row.currency)}
        </span>
      ),
    },
    {
      key: 'status',
      header: 'Status',
      sortKey: 'Status',
      render: (row) => {
        const badge =
          STATUS_BADGES[row.status] ?? STATUS_BADGES[RegistrationStatusValues.Pending]
        return (
          <Badge tone={badge.tone} dot className="whitespace-nowrap">
            {badge.label}
          </Badge>
        )
      },
    },
    {
      key: 'actions',
      header: 'Actions',
      render: (row) => {
        const canPay =
          row.status === RegistrationStatusValues.Pending &&
          Number(row.unitPrice) > 0
        const canCancel = row.status !== RegistrationStatusValues.Cancelled

        return (
          <div className="flex items-center gap-2">
            {canPay && (
              <Button
                variant="primary"
                size="sm"
                onClick={() =>
                  setPayable({
                    registrationId: row.id,
                    eventTitle: row.eventTitle,
                    ticketCode: row.ticketCode,
                    amount: Number(row.unitPrice),
                    currency: row.currency,
                  })
                }
              >
                Pay Now
              </Button>
            )}
            {canCancel && (
              <Button
                variant="secondary"
                size="sm"
                className="border-red-200 bg-red-50 text-red-700 hover:enabled:border-red-300 hover:enabled:bg-red-100"
                onClick={() =>
                  setCancellable({
                    registrationId: row.id,
                    eventTitle: row.eventTitle,
                    ticketCode: row.ticketCode,
                    unitPrice: Number(row.unitPrice),
                    status: row.status,
                  })
                }
              >
                Cancel
              </Button>
            )}
          </div>
        )
      },
    },
  ]

  return (
    <div className="space-y-6">
      <header className="space-y-5">
        <div className="space-y-1">
          <h1 className="text-2xl font-semibold tracking-tight text-slate-900 sm:text-3xl">
            My Registrations
          </h1>
          <p className="text-sm text-slate-500">
            View your event tickets, complete pending payments, or manage cancellations.
          </p>
        </div>

        <SearchSortBar
          variant="toolbar"
          debounceMs={300}
          search={query.Search}
          placeholder="Search by event or ticket code..."
          onSearch={setSearch}
          filters={
            hasSearch ? (
              <Button variant="ghost" size="sm" onClick={() => setSearch('')}>
                Clear search
              </Button>
            ) : undefined
          }
        />
      </header>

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
        emptyTitle={hasSearch ? 'No matching registrations' : 'No registrations yet'}
        emptyDescription={
          hasSearch
            ? 'No registrations matched your search. Try a different event or ticket code.'
            : 'Browse upcoming events to register for your first ticket.'
        }
        emptyAction={
          hasSearch ? (
            <Button variant="secondary" onClick={() => setSearch('')}>
              Clear search
            </Button>
          ) : (
            <Link to="/events">
              <Button variant="primary">Browse Events</Button>
            </Link>
          )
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

      <PaymentModal
        open={Boolean(payable)}
        registration={payable}
        onClose={() => setPayable(null)}
        onPaymentSucceeded={() => {
          setPayable(null)
          refetch()
        }}
        onPaymentFailed={() => {
          refetch()
        }}
      />

      <CancelRegistrationModal
        open={Boolean(cancellable)}
        registration={cancellable}
        onClose={() => setCancellable(null)}
        onCancelled={() => {
          setCancellable(null)
          refetch()
        }}
      />
    </div>
  )
}
