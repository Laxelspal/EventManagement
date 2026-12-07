import type {
  CreateEventRequest,
  EventDetails,
  EventQueryParams,
  PagedEventList,
  UpdateEventRequest,
} from '../types/api.types'
import { httpDelete, httpGet, httpPatch, httpPost, httpPut } from './api/apiClient'

const BASE_PATH = '/api/events'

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

  cancel(id: string, signal?: AbortSignal): Promise<null> {
    return httpPatch<null>(`${BASE_PATH}/${id}/cancel`, undefined, { signal })
  },

  remove(id: string, signal?: AbortSignal): Promise<null> {
    return httpDelete<null>(`${BASE_PATH}/${id}`, { signal })
  },
}
