import { NavLink } from 'react-router-dom'
import { useAuth } from '../../hooks/useAuth'
import { UserRoleValues } from '../../types/api.types'

interface SidebarProps {
  isOpen: boolean
  onClose: () => void
}

const SECTION_CLASS =
  'mx-2.5 mt-3 mb-1 text-[11px] font-semibold uppercase tracking-wider text-slate-500'

export function Sidebar({ isOpen, onClose }: SidebarProps) {
  const { isAuthenticated, hasRole } = useAuth()

  const linkClass = ({ isActive }: { isActive: boolean }) =>
    [
      'block rounded-md px-3 py-2 font-medium no-underline hover:no-underline',
      isActive
        ? 'bg-blue-50 text-blue-600'
        : 'text-slate-900 hover:bg-slate-100',
    ].join(' ')

  return (
    <>
      {isOpen && (
        <div
          className="fixed inset-x-0 top-15 bottom-0 z-150 bg-slate-900/35 md:hidden"
          role="presentation"
          onClick={onClose}
        />
      )}
      <aside
        className={[
          'fixed top-15 bottom-0 left-0 z-200 flex w-60 shrink-0 flex-col gap-1 border-r border-slate-200 bg-white px-3 py-4 shadow-xl transition-transform duration-200',
          'md:static md:top-auto md:bottom-auto md:left-auto md:z-auto md:translate-x-0 md:shadow-none',
          isOpen ? 'translate-x-0' : '-translate-x-full',
        ].join(' ')}
        aria-label="Primary navigation"
      >
        <span className={SECTION_CLASS}>Explore</span>
        <NavLink to="/events" className={linkClass} onClick={onClose}>
          Events
        </NavLink>
        <NavLink to="/categories" className={linkClass} onClick={onClose}>
          Categories
        </NavLink>

        {isAuthenticated && (
          <>
            <span className={SECTION_CLASS}>Account</span>
            <NavLink to="/my-registrations" className={linkClass} onClick={onClose}>
              My Registrations
            </NavLink>
            <NavLink to="/profile" className={linkClass} onClick={onClose}>
              Profile
            </NavLink>
          </>
        )}

        {hasRole(UserRoleValues.Organizer, UserRoleValues.Admin) && (
          <>
            <span className={SECTION_CLASS}>Organizer</span>
            <NavLink to="/organizer/events" className={linkClass} onClick={onClose}>
              Manage Events
            </NavLink>
          </>
        )}

        {hasRole(UserRoleValues.Admin) && (
          <>
            <span className={SECTION_CLASS}>Admin</span>
            <NavLink to="/admin/categories" className={linkClass} onClick={onClose}>
              Categories
            </NavLink>
          </>
        )}
      </aside>
    </>
  )
}
