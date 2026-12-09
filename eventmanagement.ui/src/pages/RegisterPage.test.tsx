import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AuthContext, type AuthContextValue } from '../context/authContext'
import { ToastContext, type ToastContextValue } from '../context/toastContext'
import { UserRoleValues, type AuthResponse } from '../types/api.types'
import { RegisterPage } from './RegisterPage'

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

function LoginProbe() {
  const location = useLocation()
  const from = (location.state as { from?: { pathname?: string } } | null)?.from
  return <div data-testid="login-probe">{from?.pathname ?? 'none'}</div>
}

interface RenderOptions {
  initialState?: unknown
  registerMock?: AuthContextValue['register']
}

function renderRegisterPage({ initialState, registerMock }: RenderOptions = {}) {
  const register =
    registerMock ??
    vi.fn<AuthContextValue['register']>().mockResolvedValue({
      accessToken: 'token-456',
      expiresAtUtc: new Date(Date.now() + 3600_000).toISOString(),
      user: {
        id: '22222222-2222-2222-2222-222222222222',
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
    login: vi.fn(),
    register,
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
          initialEntries={[{ pathname: '/register', state: initialState }]}
        >
          <Routes>
            <Route path="/register" element={<RegisterPage />} />
            <Route path="/login" element={<LoginProbe />} />
            <Route path="*" element={<LocationProbe />} />
          </Routes>
        </MemoryRouter>
      </AuthContext.Provider>
    </ToastContext.Provider>,
  )

  return { register, showToast }
}

describe('RegisterPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('validates registration fields before submitting', async () => {
    const user = userEvent.setup()
    const { register } = renderRegisterPage()

    await user.click(screen.getByRole('button', { name: 'Create Account' }))

    expect(screen.getByText('Full name is required.')).toBeInTheDocument()
    expect(screen.getByText('Email is required.')).toBeInTheDocument()
    expect(screen.getByText('Password is required.')).toBeInTheDocument()
    expect(
      screen.getByText('Confirm password is required.'),
    ).toBeInTheDocument()
    expect(register).not.toHaveBeenCalled()
  })

  it('submits valid registration and redirects to location.state.from', async () => {
    const user = userEvent.setup()
    const { register, showToast } = renderRegisterPage({
      initialState: {
        from: { pathname: '/profile', search: '', hash: '' },
      },
    })

    await user.type(screen.getByLabelText(/Full Name/i), '  Jane Doe  ')
    await user.type(screen.getByLabelText(/^Email/i), '  jane@example.com  ')
    await user.type(screen.getByLabelText(/^Password/i), 'StrongPass!1')
    await user.type(screen.getByLabelText(/Confirm Password/i), 'StrongPass!1')
    await user.click(screen.getByRole('button', { name: 'Create Account' }))

    await waitFor(() => {
      expect(register).toHaveBeenCalledWith({
        fullName: 'Jane Doe',
        email: 'jane@example.com',
        password: 'StrongPass!1',
        confirmPassword: 'StrongPass!1',
        phoneNumber: null,
      })
    })

    expect(showToast).toHaveBeenCalledWith(
      'Registration successful! Welcome.',
      'success',
    )
    expect(screen.getByTestId('location-probe')).toHaveTextContent('/profile')
  })

  it('forwards location.state when navigating back to /login', async () => {
    const user = userEvent.setup()
    renderRegisterPage({
      initialState: {
        from: { pathname: '/my-registrations', search: '', hash: '' },
      },
    })

    await user.click(screen.getByRole('link', { name: 'Log in' }))

    expect(await screen.findByTestId('login-probe')).toHaveTextContent(
      '/my-registrations',
    )
  })
})
