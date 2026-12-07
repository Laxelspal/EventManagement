import { createContext } from 'react'
import type {
  AuthResponse,
  LoginRequest,
  RegisterRequest,
  UserRole,
  UserSummary,
} from '../types/api.types'

export interface AuthContextValue {
  user: UserSummary | null
  isAuthenticated: boolean
  isInitializing: boolean
  login: (request: LoginRequest) => Promise<AuthResponse>
  register: (request: RegisterRequest) => Promise<AuthResponse>
  logout: () => void
  refreshUser: () => Promise<void>
  hasRole: (...roles: UserRole[]) => boolean
}

export const AuthContext = createContext<AuthContextValue | null>(null)
