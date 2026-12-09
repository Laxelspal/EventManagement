import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AuthContext, type AuthContextValue } from '../context/authContext'
import { ToastContext, type ToastContextValue } from '../context/toastContext'
import { UserRoleValues, type AuthResponse } from '../types/api.types'
import { LoginPage } from './LoginPage'

function LocationProbe() {
  const location = useLocation()
  return (
    <div data-testid="location-probe">
      {location.pathname}
      {location.search}
      {location.hash}
    </div>
  )
}

function RegisterProbe() {
  const location = useLocation()
  const from = (location.state as { from?: { pathname?: string } } | null)?.from
  return <div data-testid="register-probe">{from?.pathname ?? 'none'}</div>
}

interface RenderOptions {
  initialState?: unknown
  loginMock?: AuthContextValue['login']
}

function renderLoginPage({ initialState, loginMock }: RenderOptions = {}) {
  const login =
    loginMock ??
    vi.fn<AuthContextValue['login']>().mockResolvedValue({
      accessToken: 'token-123',
      expiresAtUtc: new Date(Date.now() + 3600_000).toISOString(),
      user: {
        id: '11111111-1111-1111-1111-111111111111',
        fullName: 'Jane Doe',
        email: 'jane@example.com',
        role: UserRoleValues.Attendee,
        isActive: true,
      },
    } satisfies AuthResponse)

  const showToast = vi.fn()

  const authValue: AuthContextValue = {
    user: null,
    isAuthenticated: false,
    isInitializing: false,
    login,
    register: vi.fn(),
    logout: vi.fn(),
    refreshUser: vi.fn(),
    hasRole: () => false,
  }

  const toastValue: ToastContextValue = {
    showToast,
    dismissToast: vi.fn(),
  }

  render(
    <ToastContext.Provider value={toastValue}>
      <AuthContext.Provider value={authValue}>
        <MemoryRouter
          initialEntries={[{ pathname: '/login', state: initialState }]}
        >
          <Routes>
            <Route path="/login" element={<LoginPage />} />
            <Route path="/register" element={<RegisterProbe />} />
            <Route path="*" element={<LocationProbe />} />
          </Routes>
        </MemoryRouter>
      </AuthContext.Provider>
    </ToastContext.Provider>,
  )

  return { login, showToast }
}

describe('LoginPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('validates required fields before calling login', async () => {
    const user = userEvent.setup()
    const { login } = renderLoginPage()

    await user.click(screen.getByRole('button', { name: 'Log In' }))

    expect(screen.getByText('Email is required.')).toBeInTheDocument()
    expect(screen.getByText('Password is required.')).toBeInTheDocument()
    expect(login).not.toHaveBeenCalled()
  })

  it('submits credentials and redirects to location.state.from after sign-in', async () => {
    const user = userEvent.setup()
    const { login, showToast } = renderLoginPage({
      initialState: {
        from: {
          pathname: '/my-registrations',
          search: '?page=2',
          hash: '#active',
        },
      },
    })

    await user.type(screen.getByLabelText(/Email/i), '  jane@example.com  ')
    await user.type(screen.getByLabelText(/Password/i), 'StrongPass!1')
    await user.click(screen.getByRole('button', { name: 'Log In' }))

    await waitFor(() => {
      expect(login).toHaveBeenCalledWith({
        email: 'jane@example.com',
        password: 'StrongPass!1',
      })
    })

    expect(showToast).toHaveBeenCalledWith(
      'Logged in successfully. Welcome back!',
      'success',
    )
    expect(screen.getByTestId('location-probe')).toHaveTextContent(
      '/my-registrations?page=2#active',
    )
  })

  it('falls back to /events when location.state.from is absent', async () => {
    const user = userEvent.setup()
    renderLoginPage()

    await user.type(screen.getByLabelText(/Email/i), 'jane@example.com')
    await user.type(screen.getByLabelText(/Password/i), 'StrongPass!1')
    await user.click(screen.getByRole('button', { name: 'Log In' }))

    expect(await screen.findByTestId('location-probe')).toHaveTextContent(
      '/events',
    )
  })

  it('displays API error alert when login fails', async () => {
    const user = userEvent.setup()
    const loginMock = vi
      .fn<AuthContextValue['login']>()
      .mockRejectedValue(new Error('Invalid email or password.'))

    renderLoginPage({ loginMock })

    await user.type(screen.getByLabelText(/Email/i), 'jane@example.com')
    await user.type(screen.getByLabelText(/Password/i), 'WrongPass!1')
    await user.click(screen.getByRole('button', { name: 'Log In' }))

    expect(
      await screen.findByText('Invalid email or password.'),
    ).toBeInTheDocument()
  })

  it('forwards location.state when navigating to /register', async () => {
    const user = userEvent.setup()
    renderLoginPage({
      initialState: {
        from: { pathname: '/profile', search: '', hash: '' },
      },
    })

    await user.click(screen.getByRole('link', { name: 'Create an account' }))

    expect(await screen.findByTestId('register-probe')).toHaveTextContent(
      '/profile',
    )
  })
})
