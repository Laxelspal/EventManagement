import axios, { type AxiosRequestConfig, type AxiosResponse } from 'axios'
import { env } from '../../config/env'
import type { ApiResponse } from '../../types/api.types'
import { tokenStorage } from './tokenStorage'

export class ApiError extends Error {
  readonly statusCode: number | null
  readonly isNetworkError: boolean
  readonly isCanceled: boolean

  constructor(
    message: string,
    options?: {
      statusCode?: number | null
      isNetworkError?: boolean
      isCanceled?: boolean
    },
  ) {
    super(message)
    this.name = 'ApiError'
    this.statusCode = options?.statusCode ?? null
    this.isNetworkError = options?.isNetworkError ?? false
    this.isCanceled = options?.isCanceled ?? false
  }
}

export function toApiError(error: unknown): ApiError {
  if (error instanceof ApiError) return error

  if (axios.isCancel(error)) {
    return new ApiError('Request was canceled.', { isCanceled: true })
  }

  if (axios.isAxiosError(error)) {
    const statusCode = error.response?.status ?? null
    const payload = error.response?.data as Partial<ApiResponse<unknown>> | undefined

    if (typeof payload?.error === 'string' && payload.error.trim().length > 0) {
      return new ApiError(payload.error, { statusCode })
    }

    if (!error.response) {
      return new ApiError('Unable to reach the server. Please check your connection.', {
        isNetworkError: true,
      })
    }

    return new ApiError(error.message || 'An unexpected API error occurred.', { statusCode })
  }

  return new ApiError(error instanceof Error ? error.message : 'An unexpected error occurred.')
}

export const apiClient = axios.create({
  baseURL: env.apiBaseUrl,
  timeout: 15_000,
  headers: {
    'Content-Type': 'application/json',
    Accept: 'application/json',
  },
})

apiClient.interceptors.request.use((config) => {
  const token = tokenStorage.getToken()
  if (token) {
    config.headers.Authorization = `Bearer ${token}`
  }
  return config
})

apiClient.interceptors.response.use(
  (response) => response,
  (error: unknown) => {
    const apiError = toApiError(error)
    if (apiError.statusCode === 401 && tokenStorage.getToken() !== null) {
      tokenStorage.notifyUnauthorized()
    }
    return Promise.reject(apiError)
  },
)

function cleanParams(params?: object): Record<string, unknown> | undefined {
  if (!params) return undefined
  const cleaned: Record<string, unknown> = {}

  for (const [key, value] of Object.entries(params)) {
    if (value === undefined || value === null) continue
    if (typeof value === 'string' && value.trim() === '') continue
    cleaned[key] = typeof value === 'string' ? value.trim() : value
  }

  return cleaned
}

function unwrap<T>(response: AxiosResponse<ApiResponse<T>>): T {
  const envelope = response.data
  if (!envelope || typeof envelope.success !== 'boolean') {
    throw new ApiError('Invalid API response format.', { statusCode: response.status })
  }
  if (!envelope.success) {
    throw new ApiError(envelope.error ?? 'Request failed.', { statusCode: response.status })
  }
  return envelope.data as T
}

export async function httpGet<T>(
  url: string,
  params?: object,
  config?: AxiosRequestConfig,
): Promise<T> {
  const res = await apiClient.get<ApiResponse<T>>(url, {
    ...config,
    params: cleanParams(params),
  })
  return unwrap(res)
}

export async function httpPost<TResponse, TBody = unknown>(
  url: string,
  body?: TBody,
  config?: AxiosRequestConfig,
): Promise<TResponse> {
  const res = await apiClient.post<ApiResponse<TResponse>>(url, body, config)
  return unwrap(res)
}

export async function httpPut<TResponse, TBody = unknown>(
  url: string,
  body?: TBody,
  config?: AxiosRequestConfig,
): Promise<TResponse> {
  const res = await apiClient.put<ApiResponse<TResponse>>(url, body, config)
  return unwrap(res)
}

export async function httpPatch<TResponse = null, TBody = unknown>(
  url: string,
  body?: TBody,
  config?: AxiosRequestConfig,
): Promise<TResponse> {
  const res = await apiClient.patch<ApiResponse<TResponse>>(url, body, config)
  return unwrap(res)
}

export async function httpDelete<TResponse = null>(
  url: string,
  config?: AxiosRequestConfig,
): Promise<TResponse> {
  const res = await apiClient.delete<ApiResponse<TResponse>>(url, config)
  return unwrap(res)
}
