import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AuthContext, type AuthContextValue } from '../context/authContext'
import { ToastContext, type ToastContextValue } from '../context/toastContext'
import { usersService } from '../services/users.service'
import {
  UserRoleValues,
  type UserSummary,
} from '../types/api.types'
import { UsersPage } from './UsersPage'

vi.mock('../services/users.service', () => ({
  usersService: {
    search: vi.fn(),
    getById: vi.fn(),
    updateProfile: vi.fn(),
    updateStatus: vi.fn(),
  },
}))

const ADMIN_ID = '11111111-1111-1111-1111-111111111111'
const ORGANIZER_ID = '22222222-2222-2222-2222-222222222222'
const ATTENDEE_ID = '33333333-3333-3333-3333-333333333333'

const SAMPLE_USERS: UserSummary[] = [
  {
    id: ADMIN_ID,
    fullName: 'System Admin',
    email: 'admin@eventms.local',
    phoneNumber: '+1 555-0100',
    role: UserRoleValues.Admin,
    isActive: true,
    createdAt: '2026-01-10T10:00:00Z',
  },
  {
    id: ORGANIZER_ID,
    fullName: 'Maya Organizer',
    email: 'maya@eventms.local',
    phoneNumber: '+1 555-0101',
    role: UserRoleValues.Organizer,
    isActive: true,
    createdAt: '2026-02-12T10:00:00Z',
  },
  {
    id: ATTENDEE_ID,
    fullName: 'Liam Attendee',
    email: 'liam@eventms.local',
    role: UserRoleValues.Attendee,
    isActive: false,
    createdAt: '2026-03-14T10:00:00Z',
  },
]

function renderUsersPage() {
  const showToast = vi.fn()
  const authValue: AuthContextValue = {
    user: SAMPLE_USERS[0],
    isAuthenticated: true,
    isInitializing: false,
    login: vi.fn(),
    register: vi.fn(),
    logout: vi.fn(),
    refreshUser: vi.fn(),
    hasRole: (...roles) => roles.includes(UserRoleValues.Admin),
  }

  const toastValue: ToastContextValue = {
    showToast,
    dismissToast: vi.fn(),
  }

  return {
    showToast,
    ...render(
      <ToastContext.Provider value={toastValue}>
        <AuthContext.Provider value={authValue}>
          <UsersPage />
        </AuthContext.Provider>
      </ToastContext.Provider>,
    ),
  }
}

describe('UsersPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    vi.mocked(usersService.search).mockResolvedValue({
      totalCount: SAMPLE_USERS.length,
      items: SAMPLE_USERS,
    })
  })

  it('renders users with avatars, role and status badges, and disables self-deactivation', async () => {
    renderUsersPage()

    expect(await screen.findByText('System Admin')).toBeInTheDocument()
    expect(screen.getByText('3 users')).toBeInTheDocument()
    expect(screen.getByText('SA')).toBeInTheDocument()
    expect(screen.getByText('You')).toBeInTheDocument()
    expect(screen.getByText('Maya Organizer')).toBeInTheDocument()
    expect(screen.getByText('Liam Attendee')).toBeInTheDocument()

    // Admin cannot deactivate own active account
    const selfDeactivate = screen.getByRole('button', {
      name: 'Deactivate System Admin',
    })
    expect(selfDeactivate).toBeDisabled()

    // Other active user can be deactivated
    const otherDeactivate = screen.getByRole('button', {
      name: 'Deactivate Maya Organizer',
    })
    expect(otherDeactivate).toBeEnabled()
  })

  it('filters by role and status and clears filters', async () => {
    const user = userEvent.setup()
    renderUsersPage()

    expect(await screen.findByText('System Admin')).toBeInTheDocument()

    await user.selectOptions(
      screen.getByLabelText('Filter by role'),
      String(UserRoleValues.Organizer),
    )
    expect(usersService.search).toHaveBeenLastCalledWith(
      expect.objectContaining({ Role: UserRoleValues.Organizer, Skip: 0 }),
      expect.any(AbortSignal),
    )

    await user.selectOptions(screen.getByLabelText('Filter by status'), 'inactive')
    expect(usersService.search).toHaveBeenLastCalledWith(
      expect.objectContaining({
        Role: UserRoleValues.Organizer,
        IsActive: false,
        Skip: 0,
      }),
      expect.any(AbortSignal),
    )

    await user.click(screen.getByRole('button', { name: 'Clear filters' }))
    expect(usersService.search).toHaveBeenLastCalledWith(
      expect.objectContaining({
        Search: '',
        Role: undefined,
        IsActive: undefined,
        Skip: 0,
      }),
      expect.any(AbortSignal),
    )
  })

  it('opens status confirmation modal and deactivates user on confirm', async () => {
    const user = userEvent.setup()
    vi.mocked(usersService.updateStatus).mockResolvedValue({
      ...SAMPLE_USERS[1],
      isActive: false,
    })

    const { showToast } = renderUsersPage()
    expect(await screen.findByText('Maya Organizer')).toBeInTheDocument()

    await user.click(
      screen.getByRole('button', { name: 'Deactivate Maya Organizer' }),
    )

    const dialog = screen.getByRole('dialog', { name: 'Deactivate User' })
    await user.click(within(dialog).getByRole('button', { name: 'Deactivate' }))

    expect(usersService.updateStatus).toHaveBeenCalledWith(
      ORGANIZER_ID,
      { isActive: false },
      expect.any(AbortSignal),
    )
    expect(showToast).toHaveBeenCalledWith(
      'User deactivated successfully.',
      'success',
    )
  })

  it('removes redundant sort controls, supports asc/desc column sorting, and uses unified pagination with page size 5', async () => {
    const user = userEvent.setup()
    vi.mocked(usersService.search).mockResolvedValue({
      totalCount: 15,
      items: SAMPLE_USERS,
    })

    renderUsersPage()
    expect(await screen.findByText('System Admin')).toBeInTheDocument()

    // Redundant sort dropdown and asc/desc toggle are removed
    expect(screen.queryByLabelText('Sort by')).not.toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: /Sort (ascending|descending)/i }),
    ).not.toBeInTheDocument()

    // Column sorting: 1st click ascending, 2nd click descending
    await user.click(screen.getByRole('button', { name: 'User' }))
    expect(usersService.search).toHaveBeenLastCalledWith(
      expect.objectContaining({ SortBy: 'FullName asc', IsDescending: false, Skip: 0 }),
      expect.any(AbortSignal),
    )
    expect(screen.getByRole('columnheader', { name: 'User' })).toHaveAttribute(
      'aria-sort',
      'ascending',
    )

    await user.click(screen.getByRole('button', { name: 'User' }))
    expect(usersService.search).toHaveBeenLastCalledWith(
      expect.objectContaining({ SortBy: 'FullName desc', IsDescending: true, Skip: 0 }),
      expect.any(AbortSignal),
    )
    expect(screen.getByRole('columnheader', { name: 'User' })).toHaveAttribute(
      'aria-sort',
      'descending',
    )

    // Unified Pagination with page size 5 and no "Showing ..." text
    expect(screen.queryByText(/Showing \d+/i)).not.toBeInTheDocument()
    await user.selectOptions(screen.getByLabelText('Items per page'), '5')
    expect(usersService.search).toHaveBeenLastCalledWith(
      expect.objectContaining({ Skip: 0, Take: 5 }),
      expect.any(AbortSignal),
    )

    await user.click(screen.getByRole('button', { name: 'Next page' }))
    expect(usersService.search).toHaveBeenLastCalledWith(
      expect.objectContaining({ Skip: 5, Take: 5 }),
      expect.any(AbortSignal),
    )
  })
})
