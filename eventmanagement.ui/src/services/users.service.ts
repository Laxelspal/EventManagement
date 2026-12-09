import type {
  PagedUserList,
  UpdateUserProfileRequest,
  UpdateUserStatusRequest,
  UserDetails,
  UserQueryParams,
} from '../types/api.types'
import { httpGet, httpPatch, httpPut } from './api/apiClient'

const BASE_PATH = '/api/users'

export const usersService = {
  search(query: UserQueryParams = {}, signal?: AbortSignal): Promise<PagedUserList> {
    return httpGet<PagedUserList>(BASE_PATH, query, { signal })
  },

  getById(id: string, signal?: AbortSignal): Promise<UserDetails> {
    return httpGet<UserDetails>(`${BASE_PATH}/${id}`, undefined, { signal })
  },

  updateProfile(
    id: string,
    request: UpdateUserProfileRequest,
    signal?: AbortSignal,
  ): Promise<UserDetails> {
    return httpPut<UserDetails, UpdateUserProfileRequest>(`${BASE_PATH}/${id}`, request, {
      signal,
    })
  },

  updateStatus(
    id: string,
    request: UpdateUserStatusRequest,
    signal?: AbortSignal,
  ): Promise<UserDetails> {
    return httpPatch<UserDetails, UpdateUserStatusRequest>(
      `${BASE_PATH}/${id}/status`,
      request,
      { signal },
    )
  },
}
