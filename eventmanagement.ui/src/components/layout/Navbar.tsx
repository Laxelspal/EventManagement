import { Link, useNavigate } from 'react-router-dom'
import { useAuth } from '../../hooks/useAuth'
import { Button } from '../ui'

interface NavbarProps {
  onToggleSidebar: () => void
}

export function Navbar({ onToggleSidebar }: NavbarProps) {
  const { user, isAuthenticated, logout } = useAuth()
  const navigate = useNavigate()

  const handleLogout = () => {
    logout()
    navigate('/login')
  }

  return (
    <header className="sticky top-0 z-100 flex h-15 items-center justify-between border-b border-slate-200 bg-white px-5">
      <div className="flex items-center gap-3">
        <button
          type="button"
          className="inline-flex rounded-md border border-slate-200 bg-transparent px-2 py-1 text-base md:hidden"
          onClick={onToggleSidebar}
          aria-label="Toggle navigation menu"
        >
          ☰
        </button>
        <Link
          to="/"
          className="text-base font-bold text-slate-900 no-underline hover:text-blue-600 hover:no-underline"
        >
          Event Management
        </Link>
      </div>

      <div className="flex items-center gap-3">
        {isAuthenticated ? (
          <>
            <span className="text-[13px] text-slate-500">
              {user?.fullName ?? user?.email}
            </span>
            <Button variant="secondary" size="sm" onClick={handleLogout}>
              Log out
            </Button>
          </>
        ) : (
          <>
            <Link to="/login" className="no-underline hover:no-underline">
              <Button variant="ghost" size="sm">
                Log in
              </Button>
            </Link>
            <Link to="/register" className="no-underline hover:no-underline">
              <Button variant="primary" size="sm">
                Register
              </Button>
            </Link>
          </>
        )}
      </div>
    </header>
  )
}
