import { useCallback, useRef, useState } from 'react'
import { AddEventModal } from '../components/events/AddEventModal'
import { EventCard, EventCardSkeleton } from '../components/events/EventCard'
import { canCreateEvent } from '../components/events/eventPermissions'
import { Alert, Button, EmptyState, SearchSortBar } from '../components/ui'
import { useAuth } from '../hooks/useAuth'
import { useInfiniteEvents } from '../hooks/useInfiniteEvents'
import { EventStatusValues, type EventStatus } from '../types/api.types'

const STATUS_FILTER_OPTIONS: Array<{ value: EventStatus; label: string }> = [
  { value: EventStatusValues.Draft, label: 'Draft' },
  { value: EventStatusValues.Published, label: 'Published' },
  { value: EventStatusValues.Cancelled, label: 'Cancelled' },
  { value: EventStatusValues.Completed, label: 'Completed' },
]

const INITIAL_SKELETON_COUNT = 4
const LOAD_MORE_SKELETON_COUNT = 3

const GRID_CLASS =
  'grid grid-cols-1 gap-[22px] min-[820px]:grid-cols-[repeat(auto-fill,minmax(270px,1fr))]'

export function EventsPage() {
  const { isAuthenticated, user } = useAuth()
  const [isFormModalOpen, setIsFormModalOpen] = useState(false)
  const gridRegionRef = useRef<HTMLDivElement | null>(null)

  const activeUser = isAuthenticated ? user : null
  const allowCreate = canCreateEvent(activeUser)

  const scrollToGridTop = useCallback(() => {
    const region = gridRegionRef.current
    if (region && typeof region.scrollIntoView === 'function') {
      region.scrollIntoView({ behavior: 'auto', block: 'start' })
    } else if (typeof window.scrollTo === 'function') {
      window.scrollTo(0, 0)
    }
  }, [])

  const {
    items,
    hasMore,
    isLoading,
    isLoadingMore,
    error,
    loadMoreError,
    announcement,
    search,
    status,
    hasActiveFilters,
    sentinelRef,
    setSearch,
    setStatus,
    clearFilters,
    retry,
    refresh,
  } = useInfiniteEvents(scrollToGridTop)

  const openAddModal = () => {
    if (!allowCreate) return
    setIsFormModalOpen(true)
  }

  const closeFormModal = () => {
    setIsFormModalOpen(false)
  }

  const trimmedSearch = search.trim()

  return (
    <div className="space-y-6">
      <header className="space-y-5">
        <div className="flex flex-wrap items-center justify-between gap-4">
          <div className="space-y-1">
            <h1 className="text-2xl font-semibold tracking-tight text-slate-900 sm:text-3xl">
              Events
            </h1>
            <p className="text-sm text-slate-500">
              {allowCreate
                ? 'Discover upcoming events or publish a new one.'
                : 'Discover upcoming events.'}
            </p>
          </div>
          {allowCreate && (
            <Button variant="primary" onClick={openAddModal}>
              + Add Event
            </Button>
          )}
        </div>

        <SearchSortBar
          variant="toolbar"
          debounceMs={300}
          search={search}
          placeholder="Search events..."
          onSearch={setSearch}
          filters={
            <div className="flex w-full flex-wrap items-center gap-2 sm:w-auto">
              <select
                aria-label="Filter by status"
                className="h-[42px] w-full rounded-[10px] border border-slate-200 bg-white px-3 text-sm text-slate-900 transition focus:border-blue-600 focus:outline-none focus:ring-3 focus:ring-blue-600/15 sm:w-auto"
                value={status !== undefined ? String(status) : ''}
                onChange={(e) =>
                  setStatus(
                    e.target.value
                      ? (Number(e.target.value) as EventStatus)
                      : undefined,
                  )
                }
              >
                <option value="">All Statuses</option>
                {STATUS_FILTER_OPTIONS.map((option) => (
                  <option key={option.value} value={option.value}>
                    {option.label}
                  </option>
                ))}
              </select>
              {hasActiveFilters && (
                <Button variant="ghost" size="sm" onClick={clearFilters}>
                  Clear filters
                </Button>
              )}
            </div>
          }
        />
      </header>

      <div
        ref={gridRegionRef}
        role="region"
        aria-label="Events list"
        aria-busy={isLoading || isLoadingMore}
        className="space-y-5"
      >
        <div className="sr-only" aria-live="polite" aria-atomic="true">
          {announcement}
        </div>

        {error && items.length === 0 && (
          <Alert variant="error">
            <div className="flex flex-wrap items-center justify-between gap-3">
              <span>{error}</span>
              <Button variant="secondary" size="sm" onClick={retry}>
                Try again
              </Button>
            </div>
          </Alert>
        )}

        {isLoading ? (
          <div
            className={GRID_CLASS}
            role="status"
            aria-label="Loading events"
          >
            {Array.from({ length: INITIAL_SKELETON_COUNT }, (_, index) => (
              <EventCardSkeleton key={index} />
            ))}
          </div>
        ) : items.length === 0 && !error ? (
          <EmptyState
            title={
              trimmedSearch || hasActiveFilters
                ? 'No matching events'
                : 'No events found'
            }
            description={
              trimmedSearch
                ? 'No events match. Try a different search.'
                : hasActiveFilters
                  ? 'No events match the selected filters. Try adjusting or clearing them.'
                  : allowCreate
                    ? 'Get started by creating your first event.'
                    : 'No upcoming events are available right now.'
            }
            action={
              trimmedSearch && hasActiveFilters ? (
                <Button
                  variant="secondary"
                  onClick={() => {
                    setSearch('')
                    clearFilters()
                  }}
                >
                  Clear search & filters
                </Button>
              ) : trimmedSearch ? (
                <Button variant="secondary" onClick={() => setSearch('')}>
                  Clear search
                </Button>
              ) : hasActiveFilters ? (
                <Button variant="secondary" onClick={clearFilters}>
                  Clear filters
                </Button>
              ) : allowCreate ? (
                <Button variant="primary" onClick={openAddModal}>
                  Add Event
                </Button>
              ) : undefined
            }
          />
        ) : items.length > 0 ? (
          <>
            <div className={GRID_CLASS}>
              {items.map((event) => (
                <EventCard
                  key={event.id ?? event.slug ?? String(event.title)}
                  event={event}
                />
              ))}

              {isLoadingMore &&
                Array.from({ length: LOAD_MORE_SKELETON_COUNT }, (_, index) => (
                  <EventCardSkeleton key={`loading-more-${index}`} />
                ))}
            </div>

            {hasMore && !loadMoreError && (
              <div
                ref={sentinelRef}
                data-testid="events-scroll-sentinel"
                aria-hidden="true"
                className="h-px w-full"
              />
            )}

            {loadMoreError && (
              <div
                role="alert"
                className="flex flex-wrap items-center justify-center gap-3 rounded-xl border border-slate-200 bg-white px-4 py-3 text-sm text-slate-600"
              >
                <span>{loadMoreError}</span>
                <Button variant="secondary" size="sm" onClick={retry}>
                  Try again
                </Button>
              </div>
            )}

            {!hasMore && !isLoadingMore && !loadMoreError && (
              <p className="py-2 text-center text-xs text-slate-500">
                You&apos;ve reached the end · {items.length}{' '}
                {items.length === 1 ? 'event' : 'events'}
              </p>
            )}
          </>
        ) : null}
      </div>

      {allowCreate && (
        <AddEventModal
          open={isFormModalOpen}
          eventId={null}
          onClose={closeFormModal}
          onSaved={() => refresh()}
        />
      )}
    </div>
  )
}
