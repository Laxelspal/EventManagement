import type {
  Category,
  CreateCategoryRequest,
  UpdateCategoryRequest,
} from '../types/api.types'
import { httpDelete, httpGet, httpPatch, httpPost, httpPut } from './api/apiClient'

const BASE_PATH = '/api/categories'

export const categoriesService = {
  getAll(includeInactive = false, signal?: AbortSignal): Promise<Category[]> {
    return httpGet<Category[]>(BASE_PATH, { includeInactive }, { signal })
  },

  getById(id: string, signal?: AbortSignal): Promise<Category> {
    return httpGet<Category>(`${BASE_PATH}/${id}`, undefined, { signal })
  },

  create(request: CreateCategoryRequest, signal?: AbortSignal): Promise<Category> {
    return httpPost<Category, CreateCategoryRequest>(BASE_PATH, request, { signal })
  },

  update(
    id: string,
    request: UpdateCategoryRequest,
    signal?: AbortSignal,
  ): Promise<Category> {
    return httpPut<Category, UpdateCategoryRequest>(`${BASE_PATH}/${id}`, request, {
      signal,
    })
  },

  deactivate(id: string, signal?: AbortSignal): Promise<null> {
    return httpPatch<null>(`${BASE_PATH}/${id}/deactivate`, undefined, { signal })
  },

  remove(id: string, signal?: AbortSignal): Promise<null> {
    return httpDelete<null>(`${BASE_PATH}/${id}`, { signal })
  },
}
