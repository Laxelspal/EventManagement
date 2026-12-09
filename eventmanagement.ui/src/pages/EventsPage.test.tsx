import { act, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes, useNavigate } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { AuthContext, type AuthContextValue } from '../context/authContext'
import { ToastContext, type ToastContextValue } from '../context/toastContext'
import {
  EVENTS_BATCH_SIZE,
  clearEventsInfiniteCache,
} from '../hooks/useInfiniteEvents'
import { eventsService } from '../services/events.service'
import {
  EventStatusValues,
  UserRoleValues,
  type EventListItem,
  type PagedEventList,
  type UserRole,
  type UserSummary,
} from '../types/api.types'
import { EventsPage } from './EventsPage'

vi.mock('../services/events.service', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../services/events.service')>()
  return {
    ...actual,
    eventsService: {
      search: vi.fn(),
      remove: vi.fn(),
      getById: vi.fn(),
      create: vi.fn(),
      update: vi.fn(),
      uploadImage: vi.fn(),
      deleteImage: vi.fn(),
    },
  }
})

vi.mock('../services/categories.service', () => ({
  categoriesService: {
    getAll: vi.fn().mockResolvedValue([]),
  },
}))

const ORG_A_ID = '11111111-1111-1111-1111-111111111111'

function makeEvent(index: number, overrides: Partial<EventListItem> = {}): EventListItem {
  return {
    id: `00000000-0000-0000-0000-${String(index).padStart(12, '0')}`,
    title: `Event ${index}`,
    slug: `event-${index}`,
    venueName: `Hall ${index}`,
    city: 'Austin',
    isOnline: index % 2 === 0,
    imageUrl: index === 1 ? '/uploads/events/event-1.jpg' : null,
    startAtUtc: new Date(Date.now() + index * 86400_000).toISOString(),
    endAtUtc: new Date(Date.now() + index * 86400_000 + 7200_000).toISOString(),
    capacity: 100,
    ticketPrice: 25,
    currency: 'USD',
    status: EventStatusValues.Published,
    categoryName: 'Tech',
    organizerId: ORG_A_ID,
    organizerName: 'Organizer A',
    ...overrides,
  }
}

let observerCallbacks: Array<(entries: IntersectionObserverEntry[]) => void> = []

class MockIntersectionObserver {
  private readonly callback: IntersectionObserverCallback

  constructor(callback: IntersectionObserverCallback) {
    this.callback = callback
    observerCallbacks.push((entries) => this.callback(entries, this as unknown as IntersectionObserver))
  }

  observe = vi.fn()
  unobserve = vi.fn()
  disconnect = vi.fn()
  takeRecords = vi.fn(() => [])
  readonly root = null
  readonly rootMargin = '0px 0px 300px 0px'
  readonly thresholds = [0]
}

async function triggerSentinelIntersection() {
  await waitFor(() => {
    expect(observerCallbacks.length).toBeGreaterThan(0)
  })
  const latest = observerCallbacks[observerCallbacks.length - 1]
  act(() => {
    latest([{ isIntersecting: true } as IntersectionObserverEntry])
  })
}

function DummyEventDetails() {
  const navigate = useNavigate()
  return (
    <div>
      <h1>Event Detail</h1>
      <button type="button" onClick={() => navigate(-1)}>
        Go Back
      </button>
    </div>
  )
}

function renderEventsPage(
  role: UserRole | null,
  initialEntries: string[] = ['/events'],
) {
  const user: UserSummary | null =
    role === null
      ? null
      : {
          id: ORG_A_ID,
          fullName: 'Test User',
          email: 'user@test.local',
          role,
          isActive: true,
        }

  const authValue: AuthContextValue = {
    user,
    isAuthenticated: Boolean(user),
    isInitializing: false,
    login: vi.fn(),
    register: vi.fn(),
    logout: vi.fn(),
    refreshUser: vi.fn(),
    hasRole: (...roles) => Boolean(user?.role && roles.includes(user.role)),
  }

  const toastValue: ToastContextValue = {
    showToast: vi.fn(),
    dismissToast: vi.fn(),
  }

  return render(
    <ToastContext.Provider value={toastValue}>
      <AuthContext.Provider value={authValue}>
        <MemoryRouter initialEntries={initialEntries}>
          <Routes>
            <Route path="/events" element={<EventsPage />} />
            <Route path="/events/:id" element={<DummyEventDetails />} />
          </Routes>
        </MemoryRouter>
      </AuthContext.Provider>
    </ToastContext.Provider>,
  )
}

describe('EventsPage infinite scroll and permissions', () => {
  const originalIntersectionObserver = globalThis.IntersectionObserver

  beforeEach(() => {
    vi.clearAllMocks()
    clearEventsInfiniteCache()
    observerCallbacks = []
    globalThis.IntersectionObserver =
      MockIntersectionObserver as unknown as typeof IntersectionObserver
    window.scrollTo = vi.fn()
  })

  afterEach(() => {
    globalThis.IntersectionObserver = originalIntersectionObserver
  })

  it('loads first batch, removes pagination controls, and enforces + Add Event role visibility', async () => {
    const firstBatch = [makeEvent(1), makeEvent(2), makeEvent(3)]
    vi.mocked(eventsService.search).mockResolvedValue({
      totalCount: 3,
      items: firstBatch,
    })

    const guestView = renderEventsPage(null)
    expect(await screen.findByText('Event 1')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Add Event/i })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Previous' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Next' })).not.toBeInTheDocument()
    expect(screen.queryByText(/Showing \d+/i)).not.toBeInTheDocument()
    expect(screen.getByText("You've reached the end · 3 events")).toBeInTheDocument()
    guestView.unmount()

    clearEventsInfiniteCache()
    renderEventsPage(UserRoleValues.Admin)
    expect(await screen.findByText('Event 1')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: '+ Add Event' })).toBeInTheDocument()
    expect(eventsService.search).toHaveBeenCalledWith(
      expect.objectContaining({ Skip: 0, Take: EVENTS_BATCH_SIZE }),
      expect.any(AbortSignal),
    )
  })

  it('appends pages on sentinel intersection, deduplicates ids, prevents duplicate in-flight requests, and announces results', async () => {
    const batch1 = Array.from({ length: EVENTS_BATCH_SIZE }, (_, i) => makeEvent(i + 1))
    const batch2 = [
      // Duplicate of item 12 should be deduplicated
      makeEvent(EVENTS_BATCH_SIZE),
      makeEvent(EVENTS_BATCH_SIZE + 1),
      makeEvent(EVENTS_BATCH_SIZE + 2),
    ]

    let resolveSecondBatch: ((value: PagedEventList) => void) | undefined
    vi.mocked(eventsService.search)
      .mockResolvedValueOnce({
        totalCount: EVENTS_BATCH_SIZE + 2,
        items: batch1,
      })
      .mockImplementationOnce(
        () =>
          new Promise((resolve) => {
            resolveSecondBatch = resolve
          }),
      )

    renderEventsPage(UserRoleValues.Attendee)

    expect(await screen.findByText('Event 1')).toBeInTheDocument()
    expect(screen.getAllByRole('article')).toHaveLength(EVENTS_BATCH_SIZE)
    expect(screen.getByTestId('events-scroll-sentinel')).toBeInTheDocument()

    // Trigger intersection twice rapidly while second batch is still in flight
    await triggerSentinelIntersection()
    await triggerSentinelIntersection()

    expect(eventsService.search).toHaveBeenCalledTimes(2)
    expect(eventsService.search).toHaveBeenLastCalledWith(
      expect.objectContaining({ Skip: EVENTS_BATCH_SIZE, Take: EVENTS_BATCH_SIZE }),
      expect.any(AbortSignal),
    )

    // While loading more, region is busy and existing cards stay mounted
    const region = screen.getByRole('region', { name: 'Events list' })
    expect(region).toHaveAttribute('aria-busy', 'true')
    expect(screen.getAllByRole('article')).toHaveLength(EVENTS_BATCH_SIZE)

    act(() => {
      resolveSecondBatch?.({
        totalCount: EVENTS_BATCH_SIZE + 2,
        items: batch2,
      })
    })

    expect(await screen.findByText(`Event ${EVENTS_BATCH_SIZE + 2}`)).toBeInTheDocument()
    // 12 + 2 unique new items = 14
    expect(screen.getAllByRole('article')).toHaveLength(EVENTS_BATCH_SIZE + 2)
    expect(
      screen.getByText(`You've reached the end · ${EVENTS_BATCH_SIZE + 2} events`),
    ).toBeInTheDocument()
    expect(within(region).getByText('2 more events loaded.')).toBeInTheDocument()
  })

  it('ignores stale responses when searching while loading and shows empty state on miss', async () => {
    const user = userEvent.setup()
    let resolveInitial: ((value: PagedEventList) => void) | undefined

    vi.mocked(eventsService.search)
      .mockImplementationOnce(
        () =>
          new Promise((resolve) => {
            resolveInitial = resolve
          }),
      )
      .mockResolvedValueOnce({
        totalCount: 0,
        items: [],
      })

    renderEventsPage(UserRoleValues.Attendee)

    const searchInput = screen.getByPlaceholderText('Search events...')
    await user.type(searchInput, 'nomatch')

    expect(
      await screen.findByText('No events match. Try a different search.'),
    ).toBeInTheDocument()

    // Resolve the outdated first request late; it must NOT overwrite the newer search result
    act(() => {
      resolveInitial?.({
        totalCount: 2,
        items: [makeEvent(1), makeEvent(2)],
      })
    })

    expect(screen.queryByText('Event 1')).not.toBeInTheDocument()
    expect(
      screen.getByText('No events match. Try a different search.'),
    ).toBeInTheDocument()
  })

  it('keeps loaded cards on batch error, stops auto-loading, and retries on Try again', async () => {
    const user = userEvent.setup()
    const batch1 = Array.from({ length: EVENTS_BATCH_SIZE }, (_, i) => makeEvent(i + 1))
    const batch2 = [makeEvent(EVENTS_BATCH_SIZE + 1)]

    vi.mocked(eventsService.search)
      .mockResolvedValueOnce({
        totalCount: EVENTS_BATCH_SIZE + 1,
        items: batch1,
      })
      .mockRejectedValueOnce(new Error('Network failed'))
      .mockResolvedValueOnce({
        totalCount: EVENTS_BATCH_SIZE + 1,
        items: batch2,
      })

    renderEventsPage(UserRoleValues.Attendee)
    expect(await screen.findByText('Event 1')).toBeInTheDocument()

    await triggerSentinelIntersection()

    expect(await screen.findByText("Couldn't load more events.")).toBeInTheDocument()
    expect(screen.getAllByRole('article')).toHaveLength(EVENTS_BATCH_SIZE)
    expect(screen.queryByTestId('events-scroll-sentinel')).not.toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByText(`Event ${EVENTS_BATCH_SIZE + 1}`)).toBeInTheDocument()
    expect(screen.getAllByRole('article')).toHaveLength(EVENTS_BATCH_SIZE + 1)
  })

  it('restores loaded cards and scroll position when navigating Back from event detail', async () => {
    const user = userEvent.setup()
    const batch1 = Array.from({ length: EVENTS_BATCH_SIZE }, (_, i) => makeEvent(i + 1))
    const batch2 = [makeEvent(EVENTS_BATCH_SIZE + 1)]

    vi.mocked(eventsService.search)
      .mockResolvedValueOnce({
        totalCount: EVENTS_BATCH_SIZE + 1,
        items: batch1,
      })
      .mockResolvedValueOnce({
        totalCount: EVENTS_BATCH_SIZE + 1,
        items: batch2,
      })

    renderEventsPage(UserRoleValues.Attendee)
    expect(await screen.findByText('Event 1')).toBeInTheDocument()

    await triggerSentinelIntersection()
    expect(await screen.findByText(`Event ${EVENTS_BATCH_SIZE + 1}`)).toBeInTheDocument()
    expect(eventsService.search).toHaveBeenCalledTimes(2)

    // Simulate scrolled position before opening a card
    Object.defineProperty(window, 'scrollY', { value: 640, configurable: true })
    window.dispatchEvent(new Event('scroll'))

    await user.click(screen.getByRole('link', { name: /Event 13/i }))
    expect(await screen.findByText('Event Detail')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Go Back' }))
    expect(await screen.findByText('Event 13')).toBeInTheDocument()
    expect(screen.getAllByRole('article')).toHaveLength(EVENTS_BATCH_SIZE + 1)
    // Restored from cache without re-fetching
    expect(eventsService.search).toHaveBeenCalledTimes(2)
    expect(window.scrollTo).toHaveBeenCalledWith(0, 640)
  })

  it('renders a minimal header without removed filter/sort controls and supports Status filtering', async () => {
    const user = userEvent.setup()

    vi.mocked(eventsService.search).mockResolvedValue({
      totalCount: 1,
      items: [makeEvent(1)],
    })

    renderEventsPage(UserRoleValues.Admin)

    expect(await screen.findByText('Event 1')).toBeInTheDocument()

    // Removed filter and sort controls are no longer rendered
    expect(screen.queryByLabelText('Filter by category')).not.toBeInTheDocument()
    expect(screen.queryByLabelText('Filter by location')).not.toBeInTheDocument()
    expect(screen.queryByLabelText('From date')).not.toBeInTheDocument()
    expect(screen.queryByLabelText('To date')).not.toBeInTheDocument()
    expect(screen.queryByLabelText('Sort by')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Sort (ascending|descending)/i })).not.toBeInTheDocument()

    // Status filter works and resets pagination
    const statusSelect = screen.getByLabelText('Filter by status')
    await user.selectOptions(statusSelect, String(EventStatusValues.Draft))

    await waitFor(() => {
      expect(eventsService.search).toHaveBeenLastCalledWith(
        expect.objectContaining({
          Status: EventStatusValues.Draft,
          Skip: 0,
        }),
        expect.any(AbortSignal),
      )
    })

    // Clear filters resets Status
    await user.click(screen.getByRole('button', { name: 'Clear filters' }))

    await waitFor(() => {
      expect(eventsService.search).toHaveBeenLastCalledWith(
        expect.objectContaining({
          Status: undefined,
          Skip: 0,
        }),
        expect.any(AbortSignal),
      )
    })
  })
})
