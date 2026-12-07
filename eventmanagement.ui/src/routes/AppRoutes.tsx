import { useEffect } from 'react'
import { Navigate, Route, Routes, useNavigate } from 'react-router-dom'
import { AppLayout } from '../components/layout/AppLayout'
import { useToast } from '../hooks/useToast'
import { PlaceholderPage } from '../pages/PlaceholderPage'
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
        <Route
          path="/events"
          element={
            <PlaceholderPage
              title="Events"
              description="Event Explorer with search, filters, sorting, and pagination will be built here."
            />
          }
        />
        <Route
          path="/events/:id"
          element={
            <PlaceholderPage
              title="Event Details"
              description="Event details and registration actions will be built here."
            />
          }
        />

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
          <Route
            path="/my-registrations"
            element={
              <PlaceholderPage
                title="My Registrations"
                description="Your registered events and tickets will appear here."
              />
            }
          />
          <Route
            path="/profile"
            element={
              <PlaceholderPage
                title="Profile"
                description="Your account details and settings will appear here."
              />
            }
          />
        </Route>

        {/* Organizer & Admin routes */}
        <Route
          element={
            <ProtectedRoute
              allowedRoles={[UserRoleValues.Organizer, UserRoleValues.Admin]}
            />
          }
        >
          <Route
            path="/organizer/events"
            element={
              <PlaceholderPage
                title="Manage Events"
                description="Create, edit, cancel, and manage your events here."
              />
            }
          />
        </Route>

        {/* Admin-only routes */}
        <Route element={<ProtectedRoute allowedRoles={[UserRoleValues.Admin]} />}>
          <Route
            path="/admin/categories"
            element={
              <PlaceholderPage
                title="Categories"
                description="Admin category management will be built here."
              />
            }
          />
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
