import type {
  CancelRegistrationRequest,
  CreateRegistrationRequest,
  PagedRegistrationList,
  RegistrationItem,
  RegistrationQueryParams,
} from '../types/api.types'
import { httpGet, httpPatch, httpPost } from './api/apiClient'

const BASE_PATH = '/api/registrations'

export const registrationsService = {
  create(
    request: CreateRegistrationRequest,
    signal?: AbortSignal,
  ): Promise<RegistrationItem> {
    return httpPost<RegistrationItem, CreateRegistrationRequest>(BASE_PATH, request, {
      signal,
    })
  },

  getMyRegistrations(
    query: RegistrationQueryParams = {},
    signal?: AbortSignal,
  ): Promise<PagedRegistrationList> {
    return httpGet<PagedRegistrationList>(`${BASE_PATH}/my`, query, { signal })
  },

  getEventRegistrations(
    eventId: string,
    query: RegistrationQueryParams = {},
    signal?: AbortSignal,
  ): Promise<PagedRegistrationList> {
    return httpGet<PagedRegistrationList>(
      `/api/events/${eventId}/registrations`,
      query,
      { signal },
    )
  },

  cancel(
    id: string,
    request?: CancelRegistrationRequest,
    signal?: AbortSignal,
  ): Promise<RegistrationItem> {
    return httpPatch<RegistrationItem, CancelRegistrationRequest | undefined>(
      `${BASE_PATH}/${id}/cancel`,
      request,
      { signal },
    )
  },
}
