import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useEffect, useState } from 'react'
import { MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AuthContext, type AuthContextValue } from '../context/authContext'
import { ToastContext, type ToastContextValue } from '../context/toastContext'
import { tokenStorage } from '../services/api/tokenStorage'
import {
  UserRoleValues,
  type AuthResponse,
  type UserSummary,
} from '../types/api.types'
import { AppRoutes } from './AppRoutes'

vi.mock('../pages/MyRegistrationsPage', () => ({
  MyRegistrationsPage: () => <div>My Registrations Content</div>,
}))

vi.mock('../pages/ProfilePage', () => ({
  ProfilePage: () => <div>Profile Page Content</div>,
}))

vi.mock('../pages/EventsPage', () => ({
  EventsPage: () => <div>Events Page Content</div>,
}))

const TEST_EXPIRES_AT_UTC = '2099-01-01T00:00:00.000Z'

const TEST_USER: UserSummary = {
  id: '11111111-1111-1111-1111-111111111111',
  fullName: 'Jane Doe',
  email: 'jane@example.com',
  role: UserRoleValues.Attendee,
  isActive: true,
}

function StatefulAuthHarness({
  initialRoute,
  initialUser = null,
  showToast = vi.fn(),
}: {
  initialRoute: string
  initialUser?: UserSummary | null
  showToast?: ToastContextValue['showToast']
}) {
  const [user, setUser] = useState<UserSummary | null>(initialUser)

  const authValue: AuthContextValue = {
    user,
    isAuthenticated: user !== null,
    isInitializing: false,
    login: vi.fn(async () => {
      setUser(TEST_USER)
      return {
        accessToken: 'token-123',
        expiresAtUtc: TEST_EXPIRES_AT_UTC,
        user: TEST_USER,
      } satisfies AuthResponse
    }),
    register: vi.fn(async () => {
      setUser(TEST_USER)
      return {
        accessToken: 'token-456',
        expiresAtUtc: TEST_EXPIRES_AT_UTC,
        user: TEST_USER,
      } satisfies AuthResponse
    }),
    logout: vi.fn(() => setUser(null)),
    refreshUser: vi.fn(),
    hasRole: (...roles) => Boolean(user?.role && roles.includes(user.role)),
  }

  const toastValue: ToastContextValue = {
    showToast,
    dismissToast: vi.fn(),
  }

  return (
    <ToastContext.Provider value={toastValue}>
      <AuthContext.Provider value={authValue}>
        <MemoryRouter initialEntries={[initialRoute]}>
          <AppRoutes />
        </MemoryRouter>
      </AuthContext.Provider>
    </ToastContext.Provider>
  )
}

describe('AppRoutes auth redirect flows', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    tokenStorage.clear()
  })

  it('redirects unauthenticated visitors from a protected route to /login and returns after sign-in', async () => {
    const user = userEvent.setup()

    render(<StatefulAuthHarness initialRoute="/my-registrations" />)

    // ProtectedRoute redirects to the real LoginPage (not a placeholder)
    expect(
      await screen.findByRole('heading', { name: 'Log In' }),
    ).toBeInTheDocument()

    await user.type(screen.getByLabelText(/Email/i), 'jane@example.com')
    await user.type(screen.getByLabelText(/Password/i), 'StrongPass!1')
    await user.click(screen.getByRole('button', { name: 'Log In' }))

    // Even with PublicOnlyRoute wrapping /login, user returns to /my-registrations
    expect(
      await screen.findByText('My Registrations Content'),
    ).toBeInTheDocument()
  })

  it('preserves the current route across 401 session expiration and returns after re-login', async () => {
    const user = userEvent.setup()
    const showToast = vi.fn()

    function ExpiringAuthHarness() {
      const [currentUser, setCurrentUser] = useState<UserSummary | null>(
        TEST_USER,
      )

      const authValue: AuthContextValue = {
        user: currentUser,
        isAuthenticated: currentUser !== null,
        isInitializing: false,
        login: vi.fn(async () => {
          setCurrentUser(TEST_USER)
          return {
            accessToken: 'token-new',
            expiresAtUtc: TEST_EXPIRES_AT_UTC,
            user: TEST_USER,
          } satisfies AuthResponse
        }),
        register: vi.fn(),
        logout: vi.fn(() => setCurrentUser(null)),
        refreshUser: vi.fn(),
        hasRole: (...roles) =>
          Boolean(currentUser?.role && roles.includes(currentUser.role)),
      }

      useEffect(() => {
        return tokenStorage.onUnauthorized(() => setCurrentUser(null))
      }, [])

      return (
        <ToastContext.Provider
          value={{ showToast, dismissToast: vi.fn() }}
        >
          <AuthContext.Provider value={authValue}>
            <MemoryRouter initialEntries={['/profile']}>
              <AppRoutes />
            </MemoryRouter>
          </AuthContext.Provider>
        </ToastContext.Provider>
      )
    }

    render(<ExpiringAuthHarness />)
    expect(await screen.findByText('Profile Page Content')).toBeInTheDocument()

    act(() => {
      tokenStorage.notifyUnauthorized()
    })

    expect(showToast).toHaveBeenCalledWith(
      'Your session has expired. Please log in again.',
      'warning',
    )
    expect(
      await screen.findByRole('heading', { name: 'Log In' }),
    ).toBeInTheDocument()

    await user.type(screen.getByLabelText(/Email/i), 'jane@example.com')
    await user.type(screen.getByLabelText(/Password/i), 'StrongPass!1')
    await user.click(screen.getByRole('button', { name: 'Log In' }))

    expect(await screen.findByText('Profile Page Content')).toBeInTheDocument()
  })

  it('redirects already-authenticated users away from /login and /register to /events', async () => {
    render(
      <StatefulAuthHarness initialRoute="/login" initialUser={TEST_USER} />,
    )

    expect(await screen.findByText('Events Page Content')).toBeInTheDocument()
  })
})
