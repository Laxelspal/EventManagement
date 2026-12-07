import { useCallback, useEffect, useRef, useState } from 'react'
import { toApiError } from '../services/api/apiClient'

export interface UseApiRequestResult<TData, TArgs extends unknown[]> {
  data: TData | null
  loading: boolean
  error: string | null
  execute: (...args: TArgs) => Promise<TData | null>
  reset: () => void
}

export function useApiRequest<TData, TArgs extends unknown[] = []>(
  requestFn: (signal: AbortSignal, ...args: TArgs) => Promise<TData>,
): UseApiRequestResult<TData, TArgs> {
  const [data, setData] = useState<TData | null>(null)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const abortControllerRef = useRef<AbortController | null>(null)
  const requestFnRef = useRef(requestFn)

  useEffect(() => {
    requestFnRef.current = requestFn
  }, [requestFn])

  const cancelInFlight = useCallback(() => {
    abortControllerRef.current?.abort()
    abortControllerRef.current = null
  }, [])

  useEffect(() => cancelInFlight, [cancelInFlight])

  const execute = useCallback(
    async (...args: TArgs): Promise<TData | null> => {
      cancelInFlight()
      const controller = new AbortController()
      abortControllerRef.current = controller

      setLoading(true)
      setError(null)

      try {
        const result = await requestFnRef.current(controller.signal, ...args)
        if (!controller.signal.aborted) {
          setData(result)
        }
        return result
      } catch (err: unknown) {
        const apiError = toApiError(err)
        if (!apiError.isCanceled && !controller.signal.aborted) {
          setError(apiError.message)
        }
        return null
      } finally {
        if (!controller.signal.aborted) {
          setLoading(false)
        }
      }
    },
    [cancelInFlight],
  )

  const reset = useCallback(() => {
    cancelInFlight()
    setData(null)
    setError(null)
    setLoading(false)
  }, [cancelInFlight])

  return { data, loading, error, execute, reset }
}
