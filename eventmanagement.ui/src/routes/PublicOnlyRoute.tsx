import { Navigate, Outlet } from 'react-router-dom'
import { Spinner } from '../components/ui'
import { useAuth } from '../hooks/useAuth'

export function PublicOnlyRoute() {
  const { isAuthenticated, isInitializing } = useAuth()

  if (isInitializing) {
    return <Spinner centered size="lg" label="Loading..." />
  }

  if (isAuthenticated) {
    return <Navigate to="/events" replace />
  }

  return <Outlet />
}
