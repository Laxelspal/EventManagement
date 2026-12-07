import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react'
import { tokenStorage } from '../services/api/tokenStorage'
import { authService } from '../services/auth.service'
import type {
  LoginRequest,
  RegisterRequest,
  UserRole,
  UserSummary,
} from '../types/api.types'
import { AuthContext, type AuthContextValue } from './authContext'

interface AuthProviderProps {
  children: ReactNode
}

export function AuthProvider({ children }: AuthProviderProps) {
  const [user, setUser] = useState<UserSummary | null>(null)
  const [isInitializing, setIsInitializing] = useState(() => tokenStorage.getToken() !== null)

  const refreshUser = useCallback(async () => {
    if (!tokenStorage.getToken()) {
      setUser(null)
      return
    }

    try {
      const currentUser = await authService.getCurrentUser()
      setUser(currentUser)
    } catch {
      tokenStorage.clear()
      setUser(null)
    }
  }, [])

  useEffect(() => {
    const unsubscribe = tokenStorage.onUnauthorized(() => {
      setUser(null)
    })
    return unsubscribe
  }, [])

  useEffect(() => {
    if (!isInitializing) return

    const controller = new AbortController()
    let active = true

    const restoreSession = async () => {
      try {
        const currentUser = await authService.getCurrentUser(controller.signal)
        if (active) {
          setUser(currentUser)
        }
      } catch {
        if (active && !controller.signal.aborted) {
          tokenStorage.clear()
          setUser(null)
        }
      } finally {
        if (active && !controller.signal.aborted) {
          setIsInitializing(false)
        }
      }
    }

    void restoreSession()

    return () => {
      active = false
      controller.abort()
    }
  }, [isInitializing])

  const login = useCallback(async (request: LoginRequest) => {
    const auth = await authService.login(request)
    setUser(auth.user ?? null)
    return auth
  }, [])

  const register = useCallback(async (request: RegisterRequest) => {
    const auth = await authService.register(request)
    setUser(auth.user ?? null)
    return auth
  }, [])

  const logout = useCallback(() => {
    authService.logout()
    setUser(null)
  }, [])

  const hasRole = useCallback(
    (...roles: UserRole[]) => {
      if (user?.role === undefined) return false
      return roles.includes(user.role)
    },
    [user],
  )

  const value = useMemo<AuthContextValue>(
    () => ({
      user,
      isAuthenticated: user !== null,
      isInitializing,
      login,
      register,
      logout,
      refreshUser,
      hasRole,
    }),
    [user, isInitializing, login, register, logout, refreshUser, hasRole],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
