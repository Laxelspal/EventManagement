import type {
  AuthResponse,
  LoginRequest,
  RegisterRequest,
  UserSummary,
} from '../types/api.types'
import { httpGet, httpPost } from './api/apiClient'
import { tokenStorage } from './api/tokenStorage'

const BASE_PATH = '/api/auth'

export const authService = {
  async login(request: LoginRequest, signal?: AbortSignal): Promise<AuthResponse> {
    const auth = await httpPost<AuthResponse, LoginRequest>(
      `${BASE_PATH}/login`,
      request,
      { signal },
    )
    if (auth.accessToken) {
      tokenStorage.setToken(auth.accessToken, auth.expiresAtUtc)
    }
    return auth
  },

  async register(request: RegisterRequest, signal?: AbortSignal): Promise<AuthResponse> {
    const auth = await httpPost<AuthResponse, RegisterRequest>(
      `${BASE_PATH}/register`,
      request,
      { signal },
    )
    if (auth.accessToken) {
      tokenStorage.setToken(auth.accessToken, auth.expiresAtUtc)
    }
    return auth
  },

  getCurrentUser(signal?: AbortSignal): Promise<UserSummary> {
    return httpGet<UserSummary>(`${BASE_PATH}/me`, undefined, { signal })
  },

  logout(): void {
    tokenStorage.clear()
  },
}
