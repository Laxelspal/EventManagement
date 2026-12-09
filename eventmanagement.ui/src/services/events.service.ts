import { DEFAULT_EVENT_IMAGE } from '../assets/defaultImages'
import { env } from '../config/env'
import type {
  CreateEventRequest,
  EventDetails,
  EventQueryParams,
  PagedEventList,
  UpdateEventRequest,
  UpdateEventStatusRequest,
} from '../types/api.types'
import { httpDelete, httpGet, httpPatch, httpPost, httpPut } from './api/apiClient'

const BASE_PATH = '/api/events'

export function resolveEventImageUrl(imageUrl?: string | null): string | null {
  if (!imageUrl) return null
  const trimmed = imageUrl.trim()
  if (!trimmed) return null
  if (/^(https?:\/\/|blob:|data:)/i.test(trimmed)) {
    return trimmed
  }
  const normalizedPath = trimmed.startsWith('/') ? trimmed : `/${trimmed}`
  return `${env.apiBaseUrl}${normalizedPath}`
}

export function hasEventOnlineUrl(event: {
  isOnline?: boolean | null
  onlineUrl?: string | null
}): boolean {
  return Boolean(event.onlineUrl?.trim()) || Boolean(event.isOnline)
}

export function resolveEventDisplayImage(event: {
  imageUrl?: string | null
  isOnline?: boolean | null
  onlineUrl?: string | null
}): string | null {
  const uploadedUrl = resolveEventImageUrl(event.imageUrl)
  if (uploadedUrl) {
    return uploadedUrl
  }
  if (hasEventOnlineUrl(event)) {
    return DEFAULT_EVENT_IMAGE
  }
  return null
}

export const eventsService = {
  search(query: EventQueryParams = {}, signal?: AbortSignal): Promise<PagedEventList> {
    return httpGet<PagedEventList>(BASE_PATH, query, { signal })
  },

  getById(id: string, signal?: AbortSignal): Promise<EventDetails> {
    return httpGet<EventDetails>(`${BASE_PATH}/${id}`, undefined, { signal })
  },

  create(request: CreateEventRequest, signal?: AbortSignal): Promise<EventDetails> {
    return httpPost<EventDetails, CreateEventRequest>(BASE_PATH, request, { signal })
  },

  update(
    id: string,
    request: UpdateEventRequest,
    signal?: AbortSignal,
  ): Promise<EventDetails> {
    return httpPut<EventDetails, UpdateEventRequest>(`${BASE_PATH}/${id}`, request, {
      signal,
    })
  },

  uploadImage(
    id: string,
    file: File,
    signal?: AbortSignal,
  ): Promise<EventDetails> {
    const formData = new FormData()
    formData.append('file', file)
    return httpPost<EventDetails, FormData>(`${BASE_PATH}/${id}/image`, formData, {
      signal,
      headers: { 'Content-Type': 'multipart/form-data' },
    })
  },

  deleteImage(id: string, signal?: AbortSignal): Promise<EventDetails> {
    return httpDelete<EventDetails>(`${BASE_PATH}/${id}/image`, { signal })
  },

  updateStatus(
    id: string,
    request: UpdateEventStatusRequest,
    signal?: AbortSignal,
  ): Promise<EventDetails> {
    return httpPatch<EventDetails, UpdateEventStatusRequest>(
      `${BASE_PATH}/${id}/status`,
      request,
      { signal },
    )
  },

  cancel(id: string, signal?: AbortSignal): Promise<null> {
    return httpPatch<null>(`${BASE_PATH}/${id}/cancel`, undefined, { signal })
  },

  remove(id: string, signal?: AbortSignal): Promise<null> {
    return httpDelete<null>(`${BASE_PATH}/${id}`, { signal })
  },
}
