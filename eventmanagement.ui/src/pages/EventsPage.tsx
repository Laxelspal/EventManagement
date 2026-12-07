import { useCallback, useState } from 'react'
import { AddEventModal } from '../components/events/AddEventModal'
import {
  Alert,
  Button,
  DataTable,
  Pagination,
  SearchSortBar,
  type SelectOption,
  type TableColumn,
} from '../components/ui'
import { usePaginatedQuery } from '../hooks/usePaginatedQuery'
import { eventsService } from '../services/events.service'
import {
  EventStatusValues,
  type EventListItem,
  type EventQueryParams,
} from '../types/api.types'

const SORT_OPTIONS: SelectOption[] = [
  { value: 'startAt', label: 'Start Date' },
  { value: 'title', label: 'Title' },
  { value: 'ticketPrice', label: 'Ticket Price' },
  { value: 'createdAt', label: 'Created Date' },
]

const STATUS_LABELS: Record<number, { label: string; className: string }> = {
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

function formatDateTime(value?: string): string {
  if (!value) return '—'
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? '—' : date.toLocaleString()
}

function formatPrice(price?: number | string, currency?: string): string {
  const numeric = Number(price ?? 0)
  if (numeric === 0) return 'Free'
  return `${currency ?? 'USD'} ${numeric.toFixed(2)}`
}

export function EventsPage() {
  const [isAddModalOpen, setIsAddModalOpen] = useState(false)

  const fetchEvents = useCallback(
    (query: EventQueryParams, signal: AbortSignal) => eventsService.search(query, signal),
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
    refetch,
  } = usePaginatedQuery<EventListItem, EventQueryParams>(fetchEvents, {
    SortBy: 'startAt',
    IsDescending: false,
    Take: 10,
  })

  const columns: TableColumn<EventListItem>[] = [
    {
      key: 'title',
      header: 'Event',
      render: (row) => (
        <div>
          <div className="font-medium text-slate-900">{row.title}</div>
          <div className="text-xs text-slate-500">{row.categoryName}</div>
        </div>
      ),
    },
    {
      key: 'schedule',
      header: 'Starts',
      render: (row) => formatDateTime(row.startAtUtc),
    },
    {
      key: 'location',
      header: 'Location',
      render: (row) =>
        row.isOnline ? (
          <span className="inline-flex rounded-full bg-sky-50 px-2 py-0.5 text-xs font-medium text-sky-700">
            Online
          </span>
        ) : (
          <span>{[row.venueName, row.city].filter(Boolean).join(', ') || '—'}</span>
        ),
    },
    {
      key: 'price',
      header: 'Price',
      render: (row) => formatPrice(row.ticketPrice, row.currency),
    },
    {
      key: 'capacity',
      header: 'Capacity',
      render: (row) => row.capacity ?? '—',
    },
    {
      key: 'status',
      header: 'Status',
      render: (row) => {
        const badge = STATUS_LABELS[row.status ?? EventStatusValues.Draft]
        return (
          <span
            className={`inline-flex rounded-full px-2.5 py-0.5 text-xs font-medium ${badge.className}`}
          >
            {badge.label}
          </span>
        )
      },
    },
  ]

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-semibold text-slate-900">Events</h1>
          <p className="text-sm text-slate-500">
            Browse upcoming events or create a new event.
          </p>
        </div>
        <Button variant="primary" onClick={() => setIsAddModalOpen(true)}>
          + Add Event
        </Button>
      </div>

      <SearchSortBar
        search={query.Search}
        placeholder="Search events..."
        sortBy={query.SortBy}
        isDescending={query.IsDescending}
        sortOptions={SORT_OPTIONS}
        onSearch={setSearch}
        onSortChange={setSort}
      />

      {error && <Alert variant="error">{error}</Alert>}

      <DataTable
        columns={columns}
        rows={items}
        getRowKey={(row) => row.id ?? row.slug ?? String(row.title)}
        loading={loading}
        emptyTitle="No events found"
        emptyDescription="Get started by creating your first event."
        emptyAction={
          <Button variant="primary" onClick={() => setIsAddModalOpen(true)}>
            Add Event
          </Button>
        }
      />

      {!loading && totalCount > 0 && (
        <Pagination
          page={page}
          totalPages={totalPages}
          totalCount={totalCount}
          pageSize={pageSize}
          onPageChange={setPage}
        />
      )}

      <AddEventModal
        open={isAddModalOpen}
        onClose={() => setIsAddModalOpen(false)}
        onCreated={() => refetch()}
      />
    </div>
  )
}
