import { NavLink } from 'react-router-dom'
import { useAuth } from '../../hooks/useAuth'
import { UserRoleValues } from '../../types/api.types'
import styles from './AppLayout.module.css'

interface SidebarProps {
  isOpen: boolean
  onClose: () => void
}

export function Sidebar({ isOpen, onClose }: SidebarProps) {
  const { isAuthenticated, hasRole } = useAuth()

  const linkClass = ({ isActive }: { isActive: boolean }) =>
    `${styles.navLink} ${isActive ? styles.navLinkActive : ''}`

  return (
    <>
      {isOpen && (
        <div
          className={styles.sidebarBackdrop}
          role="presentation"
          onClick={onClose}
        />
      )}
      <aside
        className={`${styles.sidebar} ${isOpen ? styles.sidebarOpen : ''}`}
        aria-label="Primary navigation"
      >
        <span className={styles.navSection}>Explore</span>
        <NavLink to="/events" className={linkClass} onClick={onClose}>
          Events
        </NavLink>

        {isAuthenticated && (
          <>
            <span className={styles.navSection}>Account</span>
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
            <span className={styles.navSection}>Organizer</span>
            <NavLink to="/organizer/events" className={linkClass} onClick={onClose}>
              Manage Events
            </NavLink>
          </>
        )}

        {hasRole(UserRoleValues.Admin) && (
          <>
            <span className={styles.navSection}>Admin</span>
            <NavLink to="/admin/categories" className={linkClass} onClick={onClose}>
              Categories
            </NavLink>
          </>
        )}
      </aside>
    </>
  )
}
