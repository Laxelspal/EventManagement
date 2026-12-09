import { Navigate, Outlet, useLocation } from 'react-router-dom'
import { resolvePostAuthRedirect } from '../components/auth/authRedirect'
import { Spinner } from '../components/ui'
import { useAuth } from '../hooks/useAuth'

export function PublicOnlyRoute() {
  const { isAuthenticated, isInitializing } = useAuth()
  const location = useLocation()

  if (isInitializing) {
    return <Spinner centered size="lg" label="Loading..." />
  }

  if (isAuthenticated) {
    return <Navigate to={resolvePostAuthRedirect(location.state)} replace />
  }

  return <Outlet />
}
