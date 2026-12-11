import { useCallback, useEffect, useLayoutEffect, useRef, useState } from 'react'
import { useNavigationType, useSearchParams } from 'react-router-dom'
import { toApiError } from '../services/api/apiClient'
import { eventsService } from '../services/events.service'
import {
  EventStatusValues,
  type EventListItem,
  type EventQueryParams,
  type EventStatus,
} from '../types/api.types'

export const EVENTS_BATCH_SIZE = 12
const DEFAULT_SORT_BY = 'StartAtUtc'
const DEFAULT_IS_DESCENDING = false
const CACHE_STORAGE_KEY = 'events:infinite-list-cache:v1'

interface EventsListCacheEntry {
  cacheKey: string
  items: EventListItem[]
  totalCount: number | null
  nextOffset: number
  hasMore: boolean
  scrollY: number
}

let memoryCache: EventsListCacheEntry | null = null

export function clearEventsInfiniteCache(): void {
  memoryCache = null
  try {
    window.sessionStorage.removeItem(CACHE_STORAGE_KEY)
  } catch {
    // Ignore storage unavailability (private browsing / restricted storage)
  }
}

const VALID_EVENT_STATUSES = new Set<number>(Object.values(EventStatusValues))

function parseStatusParam(raw: string | null): EventStatus | undefined {
  if (!raw) return undefined
  const num = Number(raw)
  return Number.isInteger(num) && VALID_EVENT_STATUSES.has(num)
    ? (num as EventStatus)
    : undefined
}

function toUtcBoundaryIso(
  dateStr: string,
  boundary: 'start' | 'end',
): string | undefined {
  const trimmed = dateStr.trim()
  if (!trimmed) return undefined
  if (/^\d{4}-\d{2}-\d{2}$/.test(trimmed)) {
    return boundary === 'start'
      ? `${trimmed}T00:00:00.000Z`
      : `${trimmed}T23:59:59.999Z`
  }
  const parsed = new Date(trimmed)
  return Number.isNaN(parsed.getTime()) ? undefined : parsed.toISOString()
}

function buildCacheKey(
  search: string,
  sortBy: string,
  isDescending: boolean,
  categoryId: string,
  location: string,
  fromDate: string,
  toDate: string,
  status?: EventStatus,
): string {
  return JSON.stringify([
    search.trim(),
    sortBy,
    isDescending,
    categoryId.trim(),
    location.trim(),
    fromDate.trim(),
    toDate.trim(),
    status ?? null,
  ])
}

function readCache(expectedKey: string): EventsListCacheEntry | null {
  if (memoryCache && memoryCache.cacheKey === expectedKey) {
    return memoryCache
  }

  try {
    const raw = window.sessionStorage.getItem(CACHE_STORAGE_KEY)
    if (!raw) return null
    const parsed = JSON.parse(raw) as EventsListCacheEntry
    if (
      parsed &&
      parsed.cacheKey === expectedKey &&
      Array.isArray(parsed.items) &&
      typeof parsed.nextOffset === 'number' &&
      typeof parsed.hasMore === 'boolean'
    ) {
      memoryCache = parsed
      return parsed
    }
  } catch {
    // Ignore malformed or restricted storage
  }

  return null
}

function writeCache(entry: EventsListCacheEntry): void {
  memoryCache = entry
  try {
    window.sessionStorage.setItem(CACHE_STORAGE_KEY, JSON.stringify(entry))
  } catch {
    // Ignore quota / restricted storage errors
  }
}

function getEventKey(event: EventListItem): string {
  return event.id ?? event.slug ?? `${event.title ?? ''}-${event.startAtUtc ?? ''}`
}

function mergeUniqueEvents(
  existing: EventListItem[],
  incoming: EventListItem[],
): { merged: EventListItem[]; addedCount: number } {
  if (incoming.length === 0) {
    return { merged: existing, addedCount: 0 }
  }

  const seen = new Set(existing.map(getEventKey))
  const uniqueIncoming: EventListItem[] = []

  for (const item of incoming) {
    const key = getEventKey(item)
    if (!seen.has(key)) {
      seen.add(key)
      uniqueIncoming.push(item)
    }
  }

  if (uniqueIncoming.length === 0) {
    return { merged: existing, addedCount: 0 }
  }

  return {
    merged: [...existing, ...uniqueIncoming],
    addedCount: uniqueIncoming.length,
  }
}

export interface UseInfiniteEventsResult {
  items: EventListItem[]
  totalCount: number | null
  hasMore: boolean
  isLoading: boolean
  isLoadingMore: boolean
  error: string | null
  loadMoreError: string | null
  announcement: string
  search: string
  sortBy: string
  isDescending: boolean
  categoryId: string
  location: string
  fromDate: string
  toDate: string
  status?: EventStatus
  hasActiveFilters: boolean
  sentinelRef: React.RefObject<HTMLDivElement | null>
  setSearch: (search: string) => void
  setSort: (sortBy: string, isDescending?: boolean) => void
  setCategoryId: (categoryId: string) => void
  setLocation: (location: string) => void
  setFromDate: (fromDate: string) => void
  setToDate: (toDate: string) => void
  setStatus: (status?: EventStatus) => void
  clearFilters: () => void
  retry: () => void
  refresh: () => void
}

export function useInfiniteEvents(
  onQueryReset?: () => void,
): UseInfiniteEventsResult {
  const [searchParams, setSearchParams] = useSearchParams()
  const navigationType = useNavigationType()

  const search = searchParams.get('search') ?? ''
  const sortBy = searchParams.get('sortBy') ?? DEFAULT_SORT_BY
  const isDescending =
    searchParams.get('desc') === 'true' ? true : DEFAULT_IS_DESCENDING
  const categoryId = searchParams.get('categoryId') ?? ''
  const location = searchParams.get('location') ?? ''
  const fromDate = searchParams.get('fromDate') ?? ''
  const toDate = searchParams.get('toDate') ?? ''
  const status = parseStatusParam(searchParams.get('status'))
  const hasActiveFilters = Boolean(
    categoryId.trim() ||
      location.trim() ||
      fromDate.trim() ||
      toDate.trim() ||
      status !== undefined,
  )

  const cacheKey = buildCacheKey(
    search,
    sortBy,
    isDescending,
    categoryId,
    location,
    fromDate,
    toDate,
    status,
  )

  const [initialRestored] = useState<EventsListCacheEntry | null>(() =>
    navigationType === 'POP' ? readCache(cacheKey) : null,
  )

  const [items, setItems] = useState<EventListItem[]>(
    () => initialRestored?.items ?? [],
  )
  const [totalCount, setTotalCount] = useState<number | null>(
    () => initialRestored?.totalCount ?? null,
  )
  const [nextOffset, setNextOffset] = useState<number>(
    () => initialRestored?.nextOffset ?? 0,
  )
  const [hasMore, setHasMore] = useState<boolean>(
    () => initialRestored?.hasMore ?? true,
  )
  const [isLoading, setIsLoading] = useState<boolean>(
    () => initialRestored === null,
  )
  const [isLoadingMore, setIsLoadingMore] = useState<boolean>(false)
  const [error, setError] = useState<string | null>(null)
  const [loadMoreError, setLoadMoreError] = useState<string | null>(null)
  const [announcement, setAnnouncement] = useState<string>('')
  const [refreshTick, setRefreshTick] = useState<number>(0)

  const sentinelRef = useRef<HTMLDivElement | null>(null)
  const inFlightRef = useRef<boolean>(false)
  const requestIdRef = useRef<number>(0)
  const activeControllerRef = useRef<AbortController | null>(null)
  const skipNextInitialFetchRef = useRef<boolean>(initialRestored !== null)
  const restoredScrollDoneRef = useRef<boolean>(false)
  const scrollYRef = useRef<number>(initialRestored?.scrollY ?? 0)
  const onQueryResetRef = useRef(onQueryReset)

  useEffect(() => {
    onQueryResetRef.current = onQueryReset
  }, [onQueryReset])

  // Keep latest state in ref so unmount can persist exact list + scroll position.
  const latestStateRef = useRef({
    cacheKey,
    items,
    totalCount,
    nextOffset,
    hasMore,
  })

  useEffect(() => {
    latestStateRef.current = {
      cacheKey,
      items,
      totalCount,
      nextOffset,
      hasMore,
    }
    if (items.length > 0) {
      writeCache({
        cacheKey,
        items,
        totalCount,
        nextOffset,
        hasMore,
        scrollY: window.scrollY,
      })
    }
  }, [cacheKey, items, totalCount, nextOffset, hasMore])

  // Track latest scroll position passively and persist on unmount for Back navigation.
  useEffect(() => {
    const captureScroll = () => {
      scrollYRef.current = window.scrollY
    }

    window.addEventListener('scroll', captureScroll, { passive: true })
    return () => {
      window.removeEventListener('scroll', captureScroll)
      const latest = latestStateRef.current
      if (latest.items.length > 0) {
        writeCache({
          ...latest,
          scrollY: Math.max(window.scrollY, scrollYRef.current),
        })
      }
    }
  }, [])

  // Restore saved scroll position immediately on Back navigation.
  useLayoutEffect(() => {
    if (!initialRestored || restoredScrollDoneRef.current) return
    restoredScrollDoneRef.current = true

    const targetY = initialRestored.scrollY
    if (targetY > 0) {
      window.scrollTo(0, targetY)
      const frame = window.requestAnimationFrame(() => {
        window.scrollTo(0, targetY)
      })
      return () => window.cancelAnimationFrame(frame)
    }
  }, [initialRestored])

  const fetchBatch = useCallback(
    async (offset: number, isInitial: boolean) => {
      if (isInitial) {
        activeControllerRef.current?.abort()
      } else if (inFlightRef.current) {
        return
      }

      const controller = new AbortController()
      activeControllerRef.current = controller
      inFlightRef.current = true
      const currentRequestId = ++requestIdRef.current

      if (isInitial) {
        setIsLoading(true)
        setIsLoadingMore(false)
        setError(null)
        setLoadMoreError(null)
      } else {
        setIsLoadingMore(true)
        setLoadMoreError(null)
      }

      const query: EventQueryParams = {
        Search: search.trim() || undefined,
        CategoryId: categoryId.trim() || undefined,
        Location: location.trim() || undefined,
        FromDateUtc: toUtcBoundaryIso(fromDate, 'start'),
        ToDateUtc: toUtcBoundaryIso(toDate, 'end'),
        Status: status,
        SortBy: sortBy.includes(' ')
          ? sortBy
          : `${sortBy} ${isDescending ? 'desc' : 'asc'}`,
        IsDescending: isDescending,
        Skip: offset,
        Take: EVENTS_BATCH_SIZE,
      }

      try {
        const result = await eventsService.search(query, controller.signal)
        if (controller.signal.aborted || currentRequestId !== requestIdRef.current) {
          return
        }

        const received = result.items ?? []
        const parsedTotal =
          result.totalCount !== undefined && result.totalCount !== null
            ? Number(result.totalCount)
            : null
        const validTotal =
          parsedTotal !== null && Number.isFinite(parsedTotal) ? parsedTotal : null

        const updatedOffset = offset + received.length
        const computedHasMore =
          received.length === 0
            ? false
            : validTotal !== null
              ? updatedOffset < validTotal
              : received.length >= EVENTS_BATCH_SIZE

        let addedCount: number
        if (isInitial) {
          const { merged, addedCount: initialAdded } = mergeUniqueEvents([], received)
          addedCount = initialAdded
          setItems(merged)
        } else {
          addedCount = mergeUniqueEvents(latestStateRef.current.items, received).addedCount
          setItems((prev) => mergeUniqueEvents(prev, received).merged)
        }

        setTotalCount(validTotal)
        setNextOffset(updatedOffset)
        setHasMore(computedHasMore)

        if (isInitial) {
          setAnnouncement(
            addedCount === 0
              ? 'No events found.'
              : `${addedCount} ${addedCount === 1 ? 'event' : 'events'} loaded.`,
          )
        } else if (addedCount > 0) {
          setAnnouncement(
            `${addedCount} more ${addedCount === 1 ? 'event' : 'events'} loaded.`,
          )
        }
      } catch (err: unknown) {
        const apiError = toApiError(err)
        if (
          apiError.isCanceled ||
          controller.signal.aborted ||
          currentRequestId !== requestIdRef.current
        ) {
          return
        }

        if (isInitial) {
          setError(apiError.message)
          setHasMore(false)
        } else {
          setLoadMoreError("Couldn't load more events.")
        }
      } finally {
        if (currentRequestId === requestIdRef.current) {
          inFlightRef.current = false
          setIsLoading(false)
          setIsLoadingMore(false)
        }
      }
    },
    [search, sortBy, isDescending, categoryId, location, fromDate, toDate, status],
  )

  // Fetch initial batch whenever query or refreshTick changes (unless restored from Back cache).
  useEffect(() => {
    if (skipNextInitialFetchRef.current) {
      skipNextInitialFetchRef.current = false
      return
    }

    void fetchBatch(0, true)

    return () => {
      activeControllerRef.current?.abort()
    }
  }, [fetchBatch, refreshTick])

  // Observe sentinel element within 300px of viewport to load next batch.
  // Re-subscribing after items.length changes also handles short viewports where
  // the sentinel remains intersecting after the first batch renders.
  useEffect(() => {
    const sentinel = sentinelRef.current
    if (
      !sentinel ||
      !hasMore ||
      isLoading ||
      isLoadingMore ||
      error ||
      loadMoreError
    ) {
      return
    }

    if (typeof IntersectionObserver === 'undefined') {
      return
    }

    const observer = new IntersectionObserver(
      (entries) => {
        if (entries.some((entry) => entry.isIntersecting) && !inFlightRef.current) {
          void fetchBatch(nextOffset, false)
        }
      },
      { rootMargin: '0px 0px 300px 0px' },
    )

    observer.observe(sentinel)
    return () => observer.disconnect()
  }, [
    hasMore,
    isLoading,
    isLoadingMore,
    error,
    loadMoreError,
    nextOffset,
    items.length,
    fetchBatch,
  ])

  const updateQueryParams = useCallback(
    (next: {
      search?: string
      sortBy?: string
      isDescending?: boolean
      categoryId?: string
      location?: string
      fromDate?: string
      toDate?: string
      status?: EventStatus | null
    }) => {
      const nextSearch = (next.search ?? search).trim()
      const nextSortBy = next.sortBy ?? sortBy
      const nextIsDescending = next.isDescending ?? isDescending
      const nextCategoryId = (next.categoryId ?? categoryId).trim()
      const nextLocation = (next.location ?? location).trim()
      const nextFromDate = (next.fromDate ?? fromDate).trim()
      const nextToDate = (next.toDate ?? toDate).trim()
      const nextStatus =
        next.status === undefined ? status : next.status === null ? undefined : next.status

      if (
        nextSearch === search.trim() &&
        nextSortBy === sortBy &&
        nextIsDescending === isDescending &&
        nextCategoryId === categoryId.trim() &&
        nextLocation === location.trim() &&
        nextFromDate === fromDate.trim() &&
        nextToDate === toDate.trim() &&
        nextStatus === status
      ) {
        return
      }

      activeControllerRef.current?.abort()
      inFlightRef.current = false
      skipNextInitialFetchRef.current = false
      clearEventsInfiniteCache()
      setItems([])
      setTotalCount(null)
      setNextOffset(0)
      setHasMore(true)
      setError(null)
      setLoadMoreError(null)
      setIsLoading(true)

      const params = new URLSearchParams(searchParams)
      if (nextSearch) {
        params.set('search', nextSearch)
      } else {
        params.delete('search')
      }

      if (nextSortBy && nextSortBy !== DEFAULT_SORT_BY) {
        params.set('sortBy', nextSortBy)
      } else {
        params.delete('sortBy')
      }

      if (nextIsDescending) {
        params.set('desc', 'true')
      } else {
        params.delete('desc')
      }

      if (nextCategoryId) {
        params.set('categoryId', nextCategoryId)
      } else {
        params.delete('categoryId')
      }

      if (nextLocation) {
        params.set('location', nextLocation)
      } else {
        params.delete('location')
      }

      if (nextFromDate) {
        params.set('fromDate', nextFromDate)
      } else {
        params.delete('fromDate')
      }

      if (nextToDate) {
        params.set('toDate', nextToDate)
      } else {
        params.delete('toDate')
      }

      if (nextStatus !== undefined) {
        params.set('status', String(nextStatus))
      } else {
        params.delete('status')
      }

      setSearchParams(params, { replace: true })
      onQueryResetRef.current?.()
    },
    [
      search,
      sortBy,
      isDescending,
      categoryId,
      location,
      fromDate,
      toDate,
      status,
      searchParams,
      setSearchParams,
    ],
  )

  const setSearch = useCallback(
    (nextSearch: string) => {
      updateQueryParams({ search: nextSearch })
    },
    [updateQueryParams],
  )

  const setSort = useCallback(
    (nextSortBy: string, nextIsDescending?: boolean) => {
      updateQueryParams({
        sortBy: nextSortBy,
        isDescending:
          nextIsDescending ?? (sortBy === nextSortBy ? !isDescending : false),
      })
    },
    [sortBy, isDescending, updateQueryParams],
  )

  const setCategoryId = useCallback(
    (nextCategoryId: string) => {
      updateQueryParams({ categoryId: nextCategoryId })
    },
    [updateQueryParams],
  )

  const setLocation = useCallback(
    (nextLocation: string) => {
      updateQueryParams({ location: nextLocation })
    },
    [updateQueryParams],
  )

  const setFromDate = useCallback(
    (nextFromDate: string) => {
      updateQueryParams({ fromDate: nextFromDate })
    },
    [updateQueryParams],
  )

  const setToDate = useCallback(
    (nextToDate: string) => {
      updateQueryParams({ toDate: nextToDate })
    },
    [updateQueryParams],
  )

  const setStatus = useCallback(
    (nextStatus?: EventStatus) => {
      updateQueryParams({ status: nextStatus ?? null })
    },
    [updateQueryParams],
  )

  const clearFilters = useCallback(() => {
    updateQueryParams({
      categoryId: '',
      location: '',
      fromDate: '',
      toDate: '',
      status: null,
    })
  }, [updateQueryParams])

  const retry = useCallback(() => {
    if (items.length === 0) {
      setError(null)
      void fetchBatch(0, true)
    } else {
      setLoadMoreError(null)
      void fetchBatch(nextOffset, false)
    }
  }, [items.length, nextOffset, fetchBatch])

  const refresh = useCallback(() => {
    clearEventsInfiniteCache()
    skipNextInitialFetchRef.current = false
    setItems([])
    setTotalCount(null)
    setNextOffset(0)
    setHasMore(true)
    setError(null)
    setLoadMoreError(null)
    setRefreshTick((tick) => tick + 1)
  }, [])

  return {
    items,
    totalCount,
    hasMore,
    isLoading,
    isLoadingMore,
    error,
    loadMoreError,
    announcement,
    search,
    sortBy,
    isDescending,
    categoryId,
    location,
    fromDate,
    toDate,
    status,
    hasActiveFilters,
    sentinelRef,
    setSearch,
    setSort,
    setCategoryId,
    setLocation,
    setFromDate,
    setToDate,
    setStatus,
    clearFilters,
    retry,
    refresh,
  }
}
