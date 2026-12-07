import { useCallback, useState } from 'react'
import { Link } from 'react-router-dom'
import { AddEventModal } from '../components/events/AddEventModal'
import {
  Alert,
  Button,
  DataTable,
  Modal,
  Pagination,
  SearchSortBar,
  type SelectOption,
  type TableColumn,
} from '../components/ui'
import { useApiRequest } from '../hooks/useApiRequest'
import { usePaginatedQuery } from '../hooks/usePaginatedQuery'
import { useToast } from '../hooks/useToast'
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
  const { showToast } = useToast()
  const [isFormModalOpen, setIsFormModalOpen] = useState(false)
  const [editingEventId, setEditingEventId] = useState<string | null>(null)
  const [eventToDelete, setEventToDelete] = useState<EventListItem | null>(null)

  const {
    loading: deleting,
    error: deleteError,
    execute: deleteEvent,
    reset: resetDelete,
  } = useApiRequest<boolean, [string]>(async (signal, id) => {
    await eventsService.remove(id, signal)
    return true
  })

  const openAddModal = () => {
    setEditingEventId(null)
    setIsFormModalOpen(true)
  }

  const openEditModal = (id: string) => {
    setEditingEventId(id)
    setIsFormModalOpen(true)
  }

  const closeFormModal = () => {
    setIsFormModalOpen(false)
    setEditingEventId(null)
  }

  const openDeleteModal = (event: EventListItem) => {
    resetDelete()
    setEventToDelete(event)
  }

  const closeDeleteModal = () => {
    if (deleting) return
    resetDelete()
    setEventToDelete(null)
  }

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

  const handleConfirmDelete = async () => {
    if (!eventToDelete?.id || deleting) return

    const deleted = await deleteEvent(eventToDelete.id)
    if (deleted) {
      showToast('Event deleted successfully.', 'success')
      resetDelete()
      setEventToDelete(null)
      if (items.length === 1 && page > 1) {
        setPage(page - 1)
      } else {
        refetch()
      }
    }
  }

  const columns: TableColumn<EventListItem>[] = [
    {
      key: 'title',
      header: 'Event',
      render: (row) => (
        <div>
          {row.id ? (
            <Link
              to={`/events/${row.id}`}
              className="font-medium text-slate-900 hover:text-blue-600 hover:underline"
            >
              {row.title}
            </Link>
          ) : (
            <div className="font-medium text-slate-900">{row.title}</div>
          )}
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
    {
      key: 'actions',
      header: 'Actions',
      render: (row) => {
        const canEdit =
          Boolean(row.id) &&
          row.status !== EventStatusValues.Cancelled &&
          row.status !== EventStatusValues.Completed

        return (
          <div className="flex items-center gap-2">
            <Button
              variant="secondary"
              size="sm"
              disabled={!canEdit}
              title={
                canEdit
                  ? 'Edit event'
                  : 'Cancelled or completed events cannot be edited'
              }
              onClick={() => row.id && openEditModal(row.id)}
            >
              Edit
            </Button>
            <Button
              variant="danger"
              size="sm"
              disabled={!row.id || deleting}
              onClick={() => openDeleteModal(row)}
            >
              Delete
            </Button>
          </div>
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
        <Button variant="primary" onClick={openAddModal}>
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
        emptyTitle={query.Search?.trim() ? 'No matching events' : 'No events found'}
        emptyDescription={
          query.Search?.trim()
            ? `No events matched "${query.Search.trim()}". Try a different search term.`
            : 'Get started by creating your first event.'
        }
        emptyAction={
          query.Search?.trim() ? (
            <Button variant="secondary" onClick={() => setSearch('')}>
              Clear search
            </Button>
          ) : (
            <Button variant="primary" onClick={openAddModal}>
              Add Event
            </Button>
          )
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
        open={isFormModalOpen}
        eventId={editingEventId}
        onClose={closeFormModal}
        onSaved={() => refetch()}
      />

      <Modal
        open={Boolean(eventToDelete)}
        title="Delete Event"
        onClose={closeDeleteModal}
        closeDisabled={deleting}
        footer={
          <>
            <Button variant="secondary" onClick={closeDeleteModal} disabled={deleting}>
              Cancel
            </Button>
            <Button
              variant="danger"
              onClick={handleConfirmDelete}
              loading={deleting}
              loadingText="Deleting..."
            >
              Delete
            </Button>
          </>
        }
      >
        <div className="space-y-3">
          {deleteError && <Alert variant="error">{deleteError}</Alert>}
          <p className="m-0 text-sm text-slate-700">
            Are you sure you want to delete{' '}
            <span className="font-semibold text-slate-900">
              {eventToDelete?.title ?? 'this event'}
            </span>
            ? This action cannot be undone.
          </p>
        </div>
      </Modal>
    </div>
  )
}
