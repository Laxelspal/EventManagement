import {
  useEffect,
  useMemo,
  useRef,
  useState,
  type KeyboardEvent as ReactKeyboardEvent,
} from 'react'
import { Link, NavLink, useLocation, useNavigate } from 'react-router-dom'
import { DEFAULT_USER_IMAGE } from '../../assets/defaultImages'
import { useAuth } from '../../hooks/useAuth'
import { useToast } from '../../hooks/useToast'
import { UserRoleValues } from '../../types/api.types'
import { LoginModal } from '../auth/LoginModal'
import { RegisterModal } from '../auth/RegisterModal'
import { Button } from '../ui'

type NavGroupId = 'explore' | 'account' | 'admin'

interface NavItem {
  label: string
  to: string
}

interface NavGroup {
  id: NavGroupId
  label: string
  items: NavItem[]
}

const FOCUS_OUTLINE_CLASS =
  'focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-blue-600'

function isRouteActive(pathname: string, to: string): boolean {
  return pathname === to || pathname.startsWith(`${to}/`)
}

function getUserInitials(fullName?: string | null, email?: string | null): string {
  const trimmedName = fullName?.trim()
  if (trimmedName) {
    const parts = trimmedName.split(/\s+/).filter(Boolean)
    if (parts.length >= 2) {
      return `${parts[0][0]}${parts[parts.length - 1][0]}`.toUpperCase()
    }
    return trimmedName.slice(0, 2).toUpperCase()
  }

  const trimmedEmail = email?.trim()
  if (trimmedEmail) {
    return trimmedEmail.slice(0, 2).toUpperCase()
  }

  return 'U'
}

function ChevronIcon({ open }: { open: boolean }) {
  return (
    <svg
      className={`h-3.5 w-3.5 shrink-0 transition-transform duration-150 ${
        open ? 'rotate-180' : ''
      }`}
      viewBox="0 0 16 16"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.75"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
    >
      <path d="M4 6l4 4 4-4" />
    </svg>
  )
}

function MenuIcon({ open }: { open: boolean }) {
  return (
    <svg
      className="h-5 w-5"
      viewBox="0 0 20 20"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.75"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
    >
      {open ? (
        <>
          <path d="M5 5l10 10" />
          <path d="M15 5L5 15" />
        </>
      ) : (
        <>
          <path d="M3.5 5.5h13" />
          <path d="M3.5 10h13" />
          <path d="M3.5 14.5h13" />
        </>
      )}
    </svg>
  )
}

export function Header() {
  const { user, isAuthenticated, hasRole, logout } = useAuth()
  const { showToast } = useToast()
  const navigate = useNavigate()
  const { pathname } = useLocation()

  const [openDropdownId, setOpenDropdownId] = useState<NavGroupId | null>(null)
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false)
  const [expandedMobileGroups, setExpandedMobileGroups] = useState<
    Partial<Record<NavGroupId, boolean>>
  >({})
  const [loginModalOpen, setLoginModalOpen] = useState(false)
  const [registerModalOpen, setRegisterModalOpen] = useState(false)
  const [failedAvatarSrc, setFailedAvatarSrc] = useState<string | null>(null)

  const headerRef = useRef<HTMLElement>(null)
  const mobileToggleRef = useRef<HTMLButtonElement>(null)
  const triggerRefs = useRef<Partial<Record<NavGroupId, HTMLButtonElement | null>>>({})
  const menuItemRefs = useRef<Partial<Record<NavGroupId, Array<HTMLAnchorElement | null>>>>({})
  const pendingFocusTargetRef = useRef<'first' | 'last' | null>(null)

  const isAdmin = hasRole(UserRoleValues.Admin)

  const navGroups = useMemo<NavGroup[]>(() => {
    const groups: NavGroup[] = [
      {
        id: 'explore',
        label: 'Explore',
        items: [{ label: 'Events', to: '/events' }],
      },
    ]

    if (isAuthenticated) {
      groups.push({
        id: 'account',
        label: 'Account',
        items: [
          { label: 'My Registrations', to: '/my-registrations' },
          { label: 'Profile', to: '/profile' },
        ],
      })
    }

    if (isAdmin) {
      groups.push({
        id: 'admin',
        label: 'Admin',
        items: [
          { label: 'Categories', to: '/admin/categories' },
          { label: 'Users', to: '/admin/users' },
        ],
      })
    }

    return groups
  }, [isAuthenticated, isAdmin])

  useEffect(() => {
    if (!openDropdownId || !pendingFocusTargetRef.current) {
      return
    }

    const items = (menuItemRefs.current[openDropdownId] ?? []).filter(
      (item): item is HTMLAnchorElement => item !== null,
    )
    if (items.length === 0) {
      pendingFocusTargetRef.current = null
      return
    }

    const targetIndex =
      pendingFocusTargetRef.current === 'last' ? items.length - 1 : 0
    items[targetIndex]?.focus()
    pendingFocusTargetRef.current = null
  }, [openDropdownId])

  useEffect(() => {
    if (!openDropdownId && !mobileMenuOpen) {
      return
    }

    const handlePointerDown = (event: MouseEvent) => {
      if (
        headerRef.current &&
        !headerRef.current.contains(event.target as Node)
      ) {
        setOpenDropdownId(null)
        setMobileMenuOpen(false)
      }
    }

    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key !== 'Escape') {
        return
      }

      if (openDropdownId) {
        const triggerToFocus = triggerRefs.current[openDropdownId]
        setOpenDropdownId(null)
        triggerToFocus?.focus()
        return
      }

      if (mobileMenuOpen) {
        setMobileMenuOpen(false)
        mobileToggleRef.current?.focus()
      }
    }

    document.addEventListener('mousedown', handlePointerDown)
    document.addEventListener('keydown', handleKeyDown)
    return () => {
      document.removeEventListener('mousedown', handlePointerDown)
      document.removeEventListener('keydown', handleKeyDown)
    }
  }, [openDropdownId, mobileMenuOpen])

  const handleLogout = () => {
    setOpenDropdownId(null)
    setMobileMenuOpen(false)
    logout()
    showToast('You have been logged out.', 'info')
    navigate('/events', { replace: true })
  }

  const handleTriggerClick = (groupId: NavGroupId) => {
    pendingFocusTargetRef.current = null
    setOpenDropdownId((current) => (current === groupId ? null : groupId))
  }

  const handleTriggerKeyDown = (
    event: ReactKeyboardEvent<HTMLButtonElement>,
    groupId: NavGroupId,
  ) => {
    const isOpen = openDropdownId === groupId

    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault()
      if (isOpen) {
        setOpenDropdownId(null)
      } else {
        pendingFocusTargetRef.current = 'first'
        setOpenDropdownId(groupId)
      }
      return
    }

    if (event.key === 'ArrowDown') {
      event.preventDefault()
      if (isOpen) {
        menuItemRefs.current[groupId]?.[0]?.focus()
      } else {
        pendingFocusTargetRef.current = 'first'
        setOpenDropdownId(groupId)
      }
      return
    }

    if (event.key === 'ArrowUp') {
      event.preventDefault()
      const items = (menuItemRefs.current[groupId] ?? []).filter(
        (item): item is HTMLAnchorElement => item !== null,
      )
      if (isOpen && items.length > 0) {
        items[items.length - 1]?.focus()
      } else {
        pendingFocusTargetRef.current = 'last'
        setOpenDropdownId(groupId)
      }
      return
    }

    if (event.key === 'Escape' && isOpen) {
      event.preventDefault()
      setOpenDropdownId(null)
    }
  }

  const handleMenuItemKeyDown = (
    event: ReactKeyboardEvent<HTMLAnchorElement>,
    groupId: NavGroupId,
    itemIndex: number,
    totalItems: number,
  ) => {
    const items = menuItemRefs.current[groupId] ?? []

    if (event.key === 'ArrowDown') {
      event.preventDefault()
      items[(itemIndex + 1) % totalItems]?.focus()
      return
    }

    if (event.key === 'ArrowUp') {
      event.preventDefault()
      items[(itemIndex - 1 + totalItems) % totalItems]?.focus()
      return
    }

    if (event.key === 'Home') {
      event.preventDefault()
      items[0]?.focus()
      return
    }

    if (event.key === 'End') {
      event.preventDefault()
      items[totalItems - 1]?.focus()
      return
    }

    if (event.key === 'Escape') {
      event.preventDefault()
      setOpenDropdownId(null)
      triggerRefs.current[groupId]?.focus()
      return
    }

    if (event.key === 'Tab') {
      setOpenDropdownId(null)
    }
  }

  const handleToggleMobileMenu = () => {
    setOpenDropdownId(null)
    setMobileMenuOpen((wasOpen) => {
      if (!wasOpen) {
        const initialExpanded: Partial<Record<NavGroupId, boolean>> = {}
        for (const group of navGroups) {
          initialExpanded[group.id] = group.items.some((item) =>
            isRouteActive(pathname, item.to),
          )
        }
        if (!Object.values(initialExpanded).some(Boolean)) {
          initialExpanded.explore = true
        }
        setExpandedMobileGroups(initialExpanded)
      }
      return !wasOpen
    })
  }

  const toggleMobileGroup = (groupId: NavGroupId) => {
    setExpandedMobileGroups((current) => ({
      ...current,
      [groupId]: !current[groupId],
    }))
  }

  const displayName = user?.fullName ?? user?.email ?? ''
  const initials = getUserInitials(user?.fullName, user?.email)
  const avatarSrc = user?.profileImageUrl?.trim() || DEFAULT_USER_IMAGE
  const showAvatarPhoto = Boolean(avatarSrc && failedAvatarSrc !== avatarSrc)

  return (
    <header
      ref={headerRef}
      className="sticky top-0 z-100 w-full border-b border-slate-200 bg-white"
    >
      <div className="mx-auto flex h-[62px] w-full max-w-[1280px] items-center justify-between gap-4 px-5">
        <div className="flex min-w-0 items-center gap-6">
          <Link
            to="/events"
            onClick={() => {
              setOpenDropdownId(null)
              setMobileMenuOpen(false)
            }}
            className={`shrink-0 rounded-md text-base font-bold tracking-tight text-slate-900 no-underline transition-colors hover:text-blue-600 hover:no-underline ${FOCUS_OUTLINE_CLASS}`}
          >
            Event Management
          </Link>

          <nav
            aria-label="Primary navigation"
            className="hidden items-center gap-1 min-[820px]:flex"
          >
            {navGroups.map((group) => {
              const isOpen = openDropdownId === group.id
              const hasActiveChild = group.items.some((item) =>
                isRouteActive(pathname, item.to),
              )
              const triggerId = `nav-trigger-${group.id}`
              const menuId = `nav-menu-${group.id}`

              return (
                <div key={group.id} className="relative">
                  <button
                    ref={(node) => {
                      triggerRefs.current[group.id] = node
                    }}
                    id={triggerId}
                    type="button"
                    aria-expanded={isOpen}
                    aria-haspopup="menu"
                    aria-controls={menuId}
                    onClick={() => handleTriggerClick(group.id)}
                    onKeyDown={(event) => handleTriggerKeyDown(event, group.id)}
                    className={[
                      'inline-flex items-center gap-1.5 rounded-lg px-3 py-2 text-sm font-medium transition-colors',
                      FOCUS_OUTLINE_CLASS,
                      hasActiveChild
                        ? 'bg-blue-50 text-blue-600'
                        : isOpen
                          ? 'bg-slate-100 text-slate-900'
                          : 'bg-transparent text-slate-600 hover:bg-slate-100 hover:text-slate-900',
                    ].join(' ')}
                  >
                    <span>{group.label}</span>
                    <ChevronIcon open={isOpen} />
                  </button>

                  {isOpen && (
                    <div
                      id={menuId}
                      role="menu"
                      aria-labelledby={triggerId}
                      className="absolute left-0 top-full z-200 mt-2 min-w-[200px] rounded-[12px] border border-slate-200 bg-white p-[6px] shadow-lg"
                    >
                      {group.items.map((item, index) => {
                        const active = isRouteActive(pathname, item.to)
                        return (
                          <NavLink
                            key={item.to}
                            ref={(node) => {
                              if (!menuItemRefs.current[group.id]) {
                                menuItemRefs.current[group.id] = []
                              }
                              menuItemRefs.current[group.id]![index] = node
                            }}
                            to={item.to}
                            role="menuitem"
                            onClick={() => setOpenDropdownId(null)}
                            onKeyDown={(event) =>
                              handleMenuItemKeyDown(
                                event,
                                group.id,
                                index,
                                group.items.length,
                              )
                            }
                            className={[
                              'block rounded-[8px] px-[12px] py-[9px] text-sm font-medium no-underline transition-colors hover:no-underline',
                              FOCUS_OUTLINE_CLASS,
                              active
                                ? 'bg-blue-50 text-blue-600'
                                : 'text-slate-900 hover:bg-blue-50 hover:text-blue-600 focus-visible:bg-blue-50 focus-visible:text-blue-600',
                            ].join(' ')}
                          >
                            {item.label}
                          </NavLink>
                        )
                      })}
                    </div>
                  )}
                </div>
              )
            })}
          </nav>
        </div>

        <div className="flex shrink-0 items-center gap-2.5">
          {isAuthenticated ? (
            <>
              <Link
                to="/profile"
                onClick={() => {
                  setOpenDropdownId(null)
                  setMobileMenuOpen(false)
                }}
                aria-label={`Profile: ${displayName}`}
                className={`inline-flex items-center gap-2.5 rounded-lg px-1.5 py-1 text-slate-600 no-underline transition-colors hover:text-blue-600 hover:no-underline ${FOCUS_OUTLINE_CLASS}`}
              >
                {showAvatarPhoto ? (
                  <img
                    src={avatarSrc}
                    alt=""
                    aria-hidden="true"
                    onError={() => setFailedAvatarSrc(avatarSrc)}
                    className="h-8 w-8 shrink-0 rounded-full border border-slate-200 object-cover"
                  />
                ) : (
                  <span
                    aria-hidden="true"
                    className="inline-flex h-8 w-8 shrink-0 items-center justify-center rounded-full border border-slate-200 bg-blue-50 text-xs font-semibold text-blue-600"
                  >
                    {initials}
                  </span>
                )}
                <span className="hidden text-[13px] font-medium min-[820px]:inline">
                  {displayName}
                </span>
              </Link>
              <Button
                variant="secondary"
                size="sm"
                onClick={handleLogout}
                className={`rounded-lg border-slate-200 px-3 py-1.5 ${FOCUS_OUTLINE_CLASS}`}
              >
                Log out
              </Button>
            </>
          ) : (
            <>
              <Button
                variant="ghost"
                size="sm"
                onClick={() => {
                  setOpenDropdownId(null)
                  setMobileMenuOpen(false)
                  setLoginModalOpen(true)
                }}
                className={FOCUS_OUTLINE_CLASS}
              >
                Log in
              </Button>
              <Button
                variant="primary"
                size="sm"
                onClick={() => {
                  setOpenDropdownId(null)
                  setMobileMenuOpen(false)
                  setRegisterModalOpen(true)
                }}
                className={FOCUS_OUTLINE_CLASS}
              >
                Register
              </Button>
            </>
          )}

          <button
            ref={mobileToggleRef}
            type="button"
            aria-expanded={mobileMenuOpen}
            aria-controls="mobile-nav-panel"
            aria-label="Toggle navigation menu"
            onClick={handleToggleMobileMenu}
            className={`inline-flex h-9 w-9 items-center justify-center rounded-lg border border-slate-200 bg-white text-slate-900 transition-colors hover:bg-slate-100 min-[820px]:hidden ${FOCUS_OUTLINE_CLASS}`}
          >
            <MenuIcon open={mobileMenuOpen} />
          </button>
        </div>
      </div>

      {mobileMenuOpen && (
        <nav
          id="mobile-nav-panel"
          aria-label="Mobile navigation"
          className="border-t border-slate-200 bg-white shadow-lg min-[820px]:hidden"
        >
          <div className="mx-auto flex w-full max-w-[1280px] flex-col gap-1 px-5 py-3">
            {navGroups.map((group) => {
              const isExpanded = Boolean(expandedMobileGroups[group.id])
              const hasActiveChild = group.items.some((item) =>
                isRouteActive(pathname, item.to),
              )
              const panelId = `mobile-nav-group-${group.id}`

              return (
                <div
                  key={group.id}
                  className="border-b border-slate-200 pb-1 last:border-b-0 last:pb-0"
                >
                  <button
                    type="button"
                    aria-expanded={isExpanded}
                    aria-controls={panelId}
                    onClick={() => toggleMobileGroup(group.id)}
                    className={[
                      'flex w-full items-center justify-between rounded-lg px-3 py-2.5 text-sm font-medium transition-colors',
                      FOCUS_OUTLINE_CLASS,
                      hasActiveChild
                        ? 'bg-blue-50 text-blue-600'
                        : 'bg-transparent text-slate-900 hover:bg-slate-100',
                    ].join(' ')}
                  >
                    <span>{group.label}</span>
                    <ChevronIcon open={isExpanded} />
                  </button>

                  {isExpanded && (
                    <div id={panelId} className="mt-1 flex flex-col gap-0.5 pl-3 pb-1">
                      {group.items.map((item) => {
                        const active = isRouteActive(pathname, item.to)
                        return (
                          <NavLink
                            key={item.to}
                            to={item.to}
                            onClick={() => setMobileMenuOpen(false)}
                            className={[
                              'block rounded-[8px] px-[12px] py-[9px] text-sm font-medium no-underline transition-colors hover:no-underline',
                              FOCUS_OUTLINE_CLASS,
                              active
                                ? 'bg-blue-50 text-blue-600'
                                : 'text-slate-600 hover:bg-blue-50 hover:text-blue-600',
                            ].join(' ')}
                          >
                            {item.label}
                          </NavLink>
                        )
                      })}
                    </div>
                  )}
                </div>
              )
            })}
          </div>
        </nav>
      )}

      <LoginModal
        open={loginModalOpen}
        onClose={() => setLoginModalOpen(false)}
      />
      <RegisterModal
        open={registerModalOpen}
        onClose={() => setRegisterModalOpen(false)}
      />
    </header>
  )
}
