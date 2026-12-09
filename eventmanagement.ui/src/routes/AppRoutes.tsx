import { useEffect } from 'react'
import { Navigate, Route, Routes, useNavigate } from 'react-router-dom'
import { AppLayout } from '../components/layout/AppLayout'
import { useToast } from '../hooks/useToast'
import { CategoriesPage } from '../pages/CategoriesPage'
import { EventDetailsPage } from '../pages/EventDetailsPage'
import { EventsPage } from '../pages/EventsPage'
import { MyRegistrationsPage } from '../pages/MyRegistrationsPage'
import { PlaceholderPage } from '../pages/PlaceholderPage'
import { ProfilePage } from '../pages/ProfilePage'
import { UsersPage } from '../pages/UsersPage'
import { tokenStorage } from '../services/api/tokenStorage'
import { UserRoleValues } from '../types/api.types'
import { ProtectedRoute } from './ProtectedRoute'
import { PublicOnlyRoute } from './PublicOnlyRoute'

export function AppRoutes() {
  const navigate = useNavigate()
  const { showToast } = useToast()

  useEffect(() => {
    return tokenStorage.onUnauthorized(() => {
      showToast('Your session has expired. Please log in again.', 'warning')
      navigate('/login', { replace: true })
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
          <Route
            path="/login"
            element={
              <PlaceholderPage
                title="Log In"
                description="Sign-in form connected to POST /api/auth/login."
              />
            }
          />
          <Route
            path="/register"
            element={
              <PlaceholderPage
                title="Register"
                description="Registration form connected to POST /api/auth/register."
              />
            }
          />
        </Route>

        {/* Authenticated routes (any role) */}
        <Route element={<ProtectedRoute />}>
          <Route path="/my-registrations" element={<MyRegistrationsPage />} />
          <Route path="/profile" element={<ProfilePage />} />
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
