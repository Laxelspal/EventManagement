import { useCallback, useEffect, useRef, useState } from 'react'
import { toApiError } from '../services/api/apiClient'

const DEFAULT_TAKE = 10

export interface PaginationParams {
  Search?: string
  SortBy?: string
  IsDescending?: boolean
  Skip?: number | string
  Take?: number | string
}

export interface PagedResponse<TItem> {
  totalCount?: number | string
  items?: TItem[]
}

export interface UsePaginatedQueryResult<TItem, TQuery extends PaginationParams> {
  items: TItem[]
  totalCount: number
  page: number
  pageSize: number
  totalPages: number
  query: TQuery
  loading: boolean
  error: string | null
  setSearch: (search: string) => void
  setSort: (sortBy: string, isDescending?: boolean) => void
  setPage: (page: number) => void
  setPageSize: (take: number) => void
  setFilters: (patch: Partial<TQuery>) => void
  refetch: () => void
}

export function usePaginatedQuery<TItem, TQuery extends PaginationParams>(
  fetcher: (query: TQuery, signal: AbortSignal) => Promise<PagedResponse<TItem>>,
  initialQuery: TQuery,
): UsePaginatedQueryResult<TItem, TQuery> {
  const [query, setQuery] = useState<TQuery>(() => ({
    Skip: 0,
    Take: DEFAULT_TAKE,
    ...initialQuery,
  }))
  const [items, setItems] = useState<TItem[]>([])
  const [totalCount, setTotalCount] = useState(0)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [refreshTick, setRefreshTick] = useState(0)

  const fetcherRef = useRef(fetcher)

  useEffect(() => {
    fetcherRef.current = fetcher
  }, [fetcher])

  useEffect(() => {
    const controller = new AbortController()
    let active = true

    const load = async () => {
      setLoading(true)
      setError(null)
      try {
        const result = await fetcherRef.current(query, controller.signal)
        if (active && !controller.signal.aborted) {
          setItems(result.items ?? [])
          setTotalCount(Number(result.totalCount ?? 0))
        }
      } catch (err: unknown) {
        const apiError = toApiError(err)
        if (active && !apiError.isCanceled && !controller.signal.aborted) {
          setError(apiError.message)
        }
      } finally {
        if (active && !controller.signal.aborted) {
          setLoading(false)
        }
      }
    }

    void load()

    return () => {
      active = false
      controller.abort()
    }
  }, [query, refreshTick])

  const pageSize = Math.max(1, Number(query.Take ?? DEFAULT_TAKE))
  const page = Math.floor(Number(query.Skip ?? 0) / pageSize) + 1
  const totalPages = Math.max(1, Math.ceil(totalCount / pageSize))

  const setSearch = useCallback((search: string) => {
    setQuery((prev) => {
      if ((prev.Search ?? '') === search) return prev
      return { ...prev, Search: search, Skip: 0 }
    })
  }, [])

  const setSort = useCallback((sortField: string, isDescending?: boolean) => {
    setQuery((prev) => {
      const nextDesc = isDescending ?? prev.SortBy === `${sortField} asc`
      return {
        ...prev,
        SortBy: `${sortField} ${nextDesc ? 'desc' : 'asc'}`,
        IsDescending: nextDesc,
        Skip: 0,
      }
    })
  }, [])

  const setPage = useCallback((nextPage: number) => {
    setQuery((prev) => {
      const take = Math.max(1, Number(prev.Take ?? DEFAULT_TAKE))
      return { ...prev, Skip: Math.max(0, nextPage - 1) * take }
    })
  }, [])

  const setPageSize = useCallback((take: number) => {
    const normalized = Math.min(100, Math.max(1, take))
    setQuery((prev) => ({ ...prev, Take: normalized, Skip: 0 }))
  }, [])

  const setFilters = useCallback((patch: Partial<TQuery>) => {
    setQuery((prev) => ({ ...prev, ...patch, Skip: 0 }))
  }, [])

  const refetch = useCallback(() => {
    setRefreshTick((tick) => tick + 1)
  }, [])

  return {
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
  }
}
