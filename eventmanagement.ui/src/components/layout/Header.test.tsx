import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { describe, expect, it, vi } from 'vitest'
import { AuthContext, type AuthContextValue } from '../../context/authContext'
import { ToastContext, type ToastContextValue } from '../../context/toastContext'
import {
  UserRoleValues,
  type UserRole,
  type UserSummary,
} from '../../types/api.types'
import { Header } from './Header'

interface RenderHeaderOptions {
  role: UserRole | null
  initialRoute?: string
  fullName?: string
}

function renderHeader({
  role,
  initialRoute = '/events',
  fullName = 'System Admin',
}: RenderHeaderOptions) {
  const user: UserSummary | null =
    role === null
      ? null
      : {
          id: '11111111-1111-1111-1111-111111111111',
          fullName,
          email: 'user@test.local',
          role,
          isActive: true,
        }

  const logout = vi.fn()
  const showToast = vi.fn()

  const authValue: AuthContextValue = {
    user,
    isAuthenticated: Boolean(user),
    isInitializing: false,
    login: vi.fn(),
    register: vi.fn(),
    logout,
    refreshUser: vi.fn(),
    hasRole: (...roles) => Boolean(user?.role && roles.includes(user.role)),
  }

  const toastValue: ToastContextValue = {
    showToast,
    dismissToast: vi.fn(),
  }

  const view = render(
    <ToastContext.Provider value={toastValue}>
      <AuthContext.Provider value={authValue}>
        <MemoryRouter initialEntries={[initialRoute]}>
          <Header />
          <div data-testid="outside-area">Outside</div>
        </MemoryRouter>
      </AuthContext.Provider>
    </ToastContext.Provider>,
  )

  return { ...view, logout, showToast }
}

describe('Header navigation and accessibility', () => {
  it.each([
    ['Guest', null],
    ['Attendee', UserRoleValues.Attendee],
    ['Organizer', UserRoleValues.Organizer],
    ['Admin', UserRoleValues.Admin],
  ] as const)(
    'never renders an Organizer group or Manage Events link for %s',
    async (_, role) => {
      const user = userEvent.setup()
      renderHeader({ role })

      const exploreButton = screen.getByRole('button', { name: 'Explore' })
      expect(exploreButton).toHaveAttribute('aria-haspopup', 'menu')
      expect(exploreButton).toHaveAttribute('aria-expanded', 'false')

      await user.click(exploreButton)
      expect(screen.getByRole('menuitem', { name: 'Events' })).toHaveAttribute(
        'href',
        '/events',
      )
      expect(screen.queryByText('Organizer')).not.toBeInTheDocument()
      expect(
        screen.queryByRole('menuitem', { name: 'Manage Events' }),
      ).not.toBeInTheDocument()
    },
  )

  it('enforces role-based visibility for Account and Admin dropdowns and reaches all routes', async () => {
    const user = userEvent.setup()

    // Guest: Explore only + Log in / Register
    const guestView = renderHeader({ role: null })
    expect(screen.getByRole('link', { name: 'Event Management' })).toHaveAttribute(
      'href',
      '/events',
    )
    expect(screen.getByRole('button', { name: 'Explore' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Account' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Admin' })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Log in' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Register' })).toBeInTheDocument()
    guestView.unmount()

    // Organizer: Explore + Account, no Admin
    const organizerView = renderHeader({
      role: UserRoleValues.Organizer,
      fullName: 'Jane Organizer',
    })
    const organizerProfileLink = screen.getByRole('link', {
      name: 'Profile: Jane Organizer',
    })
    expect(organizerProfileLink.querySelector('img')).not.toBeNull()
    expect(screen.getByText('Jane Organizer')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Log out' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Admin' })).not.toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Account' }))
    expect(
      screen.getByRole('menuitem', { name: 'My Registrations' }),
    ).toHaveAttribute('href', '/my-registrations')
    expect(screen.getByRole('menuitem', { name: 'Profile' })).toHaveAttribute(
      'href',
      '/profile',
    )
    organizerView.unmount()

    // Admin: Explore + Account + Admin
    renderHeader({ role: UserRoleValues.Admin, fullName: 'System Admin' })
    const adminProfileLink = screen.getByRole('link', {
      name: 'Profile: System Admin',
    })
    expect(adminProfileLink.querySelector('img')).not.toBeNull()
    expect(screen.getByText('System Admin')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Admin' }))
    expect(screen.getByRole('menuitem', { name: 'Categories' })).toHaveAttribute(
      'href',
      '/admin/categories',
    )
    expect(screen.getByRole('menuitem', { name: 'Users' })).toHaveAttribute(
      'href',
      '/admin/users',
    )
  })

  it('keeps only one dropdown open at a time and closes on outside click or item selection', async () => {
    const user = userEvent.setup()
    renderHeader({ role: UserRoleValues.Admin })

    const exploreTrigger = screen.getByRole('button', { name: 'Explore' })
    const accountTrigger = screen.getByRole('button', { name: 'Account' })

    await user.click(exploreTrigger)
    expect(exploreTrigger).toHaveAttribute('aria-expanded', 'true')
    expect(screen.getByRole('menu')).toBeInTheDocument()

    await user.click(accountTrigger)
    expect(exploreTrigger).toHaveAttribute('aria-expanded', 'false')
    expect(accountTrigger).toHaveAttribute('aria-expanded', 'true')
    expect(screen.getAllByRole('menu')).toHaveLength(1)

    await user.click(screen.getByTestId('outside-area'))
    expect(accountTrigger).toHaveAttribute('aria-expanded', 'false')
    expect(screen.queryByRole('menu')).not.toBeInTheDocument()

    await user.click(accountTrigger)
    await user.click(screen.getByRole('menuitem', { name: 'Profile' }))
    expect(accountTrigger).toHaveAttribute('aria-expanded', 'false')
    expect(screen.queryByRole('menu')).not.toBeInTheDocument()
  })

  it('supports keyboard navigation (Enter/Space, Arrow keys, Escape)', async () => {
    const user = userEvent.setup()
    renderHeader({ role: UserRoleValues.Admin })

    const accountTrigger = screen.getByRole('button', { name: 'Account' })
    accountTrigger.focus()

    await user.keyboard('{Enter}')
    expect(accountTrigger).toHaveAttribute('aria-expanded', 'true')

    const myRegItem = screen.getByRole('menuitem', { name: 'My Registrations' })
    const profileItem = screen.getByRole('menuitem', { name: 'Profile' })
    expect(myRegItem).toHaveFocus()

    await user.keyboard('{ArrowDown}')
    expect(profileItem).toHaveFocus()

    await user.keyboard('{ArrowDown}')
    expect(myRegItem).toHaveFocus()

    await user.keyboard('{ArrowUp}')
    expect(profileItem).toHaveFocus()

    await user.keyboard('{Escape}')
    expect(accountTrigger).toHaveAttribute('aria-expanded', 'false')
    expect(accountTrigger).toHaveFocus()
  })

  it('highlights the trigger when a child route is active', () => {
    const { unmount } = renderHeader({
      role: UserRoleValues.Admin,
      initialRoute: '/events/42',
    })
    expect(screen.getByRole('button', { name: 'Explore' }).className).toContain(
      'bg-blue-50 text-blue-600',
    )
    expect(screen.getByRole('button', { name: 'Admin' }).className).not.toContain(
      'bg-blue-50 text-blue-600',
    )
    unmount()

    renderHeader({
      role: UserRoleValues.Admin,
      initialRoute: '/admin/users',
    })
    expect(screen.getByRole('button', { name: 'Admin' }).className).toContain(
      'bg-blue-50 text-blue-600',
    )
  })

  it('toggles mobile navigation panel with stacked expandable sections', async () => {
    const user = userEvent.setup()
    renderHeader({ role: UserRoleValues.Admin, initialRoute: '/events' })

    const toggleButton = screen.getByRole('button', {
      name: 'Toggle navigation menu',
    })
    expect(toggleButton).toHaveAttribute('aria-expanded', 'false')

    await user.click(toggleButton)
    expect(toggleButton).toHaveAttribute('aria-expanded', 'true')

    const mobileNav = screen.getByRole('navigation', {
      name: 'Mobile navigation',
    })
    const adminSectionButton = within(mobileNav).getByRole('button', {
      name: 'Admin',
    })
    expect(adminSectionButton).toHaveAttribute('aria-expanded', 'false')

    await user.click(adminSectionButton)
    expect(adminSectionButton).toHaveAttribute('aria-expanded', 'true')
    const usersLink = within(mobileNav).getByRole('link', { name: 'Users' })
    expect(usersLink).toHaveAttribute('href', '/admin/users')

    await user.click(usersLink)
    expect(toggleButton).toHaveAttribute('aria-expanded', 'false')
  })
})
