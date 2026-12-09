import { useEffect, useRef } from 'react'
import { Navigate, Route, Routes, useLocation, useNavigate } from 'react-router-dom'
import { AppLayout } from '../components/layout/AppLayout'
import { useToast } from '../hooks/useToast'
import { CategoriesPage } from '../pages/CategoriesPage'
import { EventAttendeesPage } from '../pages/EventAttendeesPage'
import { EventDetailsPage } from '../pages/EventDetailsPage'
import { EventsPage } from '../pages/EventsPage'
import { LoginPage } from '../pages/LoginPage'
import { MyRegistrationsPage } from '../pages/MyRegistrationsPage'
import { PlaceholderPage } from '../pages/PlaceholderPage'
import { ProfilePage } from '../pages/ProfilePage'
import { RegisterPage } from '../pages/RegisterPage'
import { UsersPage } from '../pages/UsersPage'
import { tokenStorage } from '../services/api/tokenStorage'
import { UserRoleValues } from '../types/api.types'
import { ProtectedRoute } from './ProtectedRoute'
import { PublicOnlyRoute } from './PublicOnlyRoute'

export function AppRoutes() {
  const navigate = useNavigate()
  const location = useLocation()
  const locationRef = useRef(location)
  const { showToast } = useToast()

  useEffect(() => {
    locationRef.current = location
  }, [location])

  useEffect(() => {
    return tokenStorage.onUnauthorized(() => {
      showToast('Your session has expired. Please log in again.', 'warning')
      const current = locationRef.current
      const isAuthPath =
        current.pathname === '/login' || current.pathname === '/register'
      navigate('/login', {
        replace: true,
        state: isAuthPath ? current.state : { from: current },
      })
    })
  }, [navigate, showToast])

  return (
    <Routes>
      <Route element={<AppLayout />}>
        <Route index element={<Navigate to="/events" replace />} />

        {/* Public routes */}
        <Route path="/events" element={<EventsPage />} />
        <Route path="/categories" element={<Navigate to="/events" replace />} />
        <Route path="/organizer/events" element={<Navigate to="/events" replace />} />
        <Route path="/events/:id" element={<EventDetailsPage />} />

        {/* Guest-only auth routes */}
        <Route element={<PublicOnlyRoute />}>
          <Route path="/login" element={<LoginPage />} />
          <Route path="/register" element={<RegisterPage />} />
        </Route>

        {/* Authenticated routes (any role) */}
        <Route element={<ProtectedRoute />}>
          <Route path="/my-registrations" element={<MyRegistrationsPage />} />
          <Route path="/profile" element={<ProfilePage />} />
        </Route>

        {/* Organizer & Admin routes */}
        <Route
          element={
            <ProtectedRoute
              allowedRoles={[UserRoleValues.Organizer, UserRoleValues.Admin]}
            />
          }
        >
          <Route path="/events/:id/attendees" element={<EventAttendeesPage />} />
        </Route>

        {/* Admin-only routes */}
        <Route element={<ProtectedRoute allowedRoles={[UserRoleValues.Admin]} />}>
          <Route path="/admin/categories" element={<CategoriesPage />} />
          <Route path="/admin/users" element={<UsersPage />} />
        </Route>

        <Route
          path="/unauthorized"
          element={
            <PlaceholderPage
              title="Access Denied"
              description="You do not have permission to view this page."
              showHomeLink
            />
          }
        />
        <Route
          path="*"
          element={
            <PlaceholderPage
              title="Page Not Found"
              description="The page you are looking for does not exist."
              showHomeLink
            />
          }
        />
      </Route>
    </Routes>
  )
}
