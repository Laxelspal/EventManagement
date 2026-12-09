import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { useApiRequest } from '../../hooks/useApiRequest'
import { useAuth } from '../../hooks/useAuth'
import { useToast } from '../../hooks/useToast'
import { usersService } from '../../services/users.service'
import {
  UserRoleValues,
  type UpdateUserProfileRequest,
  type UserDetails,
  type UserRole,
} from '../../types/api.types'
import { Alert, Button, InputField, Modal, SelectField, Spinner } from '../ui'
import {
  fromUserDetails,
  INITIAL_USER_FORM_VALUES,
  toUpdateUserProfileRequest,
  USER_ROLE_BADGES,
  USER_ROLE_OPTIONS,
  validateUserForm,
  type UserFormErrors,
  type UserFormValues,
} from './userForm'

export type UserModalMode = 'view' | 'edit'

interface UserDetailsModalProps {
  open: boolean
  userId: string | null
  mode: UserModalMode
  onModeChange: (mode: UserModalMode) => void
  onClose: () => void
  onSaved: (updated: UserDetails) => void
}

function formatDateTime(value?: string | null): string {
  if (!value) return '—'
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? '—' : date.toLocaleString()
}

export function UserDetailsModal({
  open,
  userId,
  mode,
  onModeChange,
  onClose,
  onSaved,
}: UserDetailsModalProps) {
  const { user: currentUser, refreshUser } = useAuth()
  const { showToast } = useToast()
  const [values, setValues] = useState<UserFormValues>(INITIAL_USER_FORM_VALUES)
  const [errors, setErrors] = useState<UserFormErrors>({})

  const {
    data: userDetails,
    loading: loadingUser,
    error: loadUserError,
    execute: loadUserDetails,
    reset: resetLoadUser,
  } = useApiRequest<UserDetails, [string]>((signal, id) => usersService.getById(id, signal))

  const {
    loading: submitting,
    error: submitError,
    execute: saveProfile,
    reset: resetSaveRequest,
  } = useApiRequest<UserDetails, [string, UpdateUserProfileRequest]>((signal, id, payload) =>
    usersService.updateProfile(id, payload, signal),
  )

  const isSelf = Boolean(userId && currentUser?.id === userId)

  const fetchDetails = useCallback(
    (id: string) => {
      void loadUserDetails(id).then((details) => {
        if (details) {
          setValues(fromUserDetails(details))
          setErrors({})
        }
      })
    },
    [loadUserDetails],
  )

  useEffect(() => {
    if (!open || !userId) return
    fetchDetails(userId)
  }, [open, userId, fetchDetails])

  const resetModal = useCallback(() => {
    setValues(INITIAL_USER_FORM_VALUES)
    setErrors({})
    resetLoadUser()
    resetSaveRequest()
  }, [resetLoadUser, resetSaveRequest])

  const handleClose = useCallback(() => {
    if (submitting) return
    resetModal()
    onClose()
  }, [submitting, resetModal, onClose])

  const handleFieldChange = <K extends keyof UserFormValues>(
    field: K,
    value: UserFormValues[K],
  ) => {
    setValues((prev) => ({ ...prev, [field]: value }))
    setErrors((prev) => {
      if (!prev[field]) return prev
      const next = { ...prev }
      delete next[field]
      return next
    })
  }

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    if (!userId) return

    const validationErrors = validateUserForm(values)
    if (Object.keys(validationErrors).length > 0) {
      setErrors(validationErrors)
      return
    }

    const payload = toUpdateUserProfileRequest(values)
    const updated = await saveProfile(userId, payload)
    if (updated) {
      showToast('User updated successfully.', 'success')
      if (isSelf) {
        await refreshUser()
      }
      resetModal()
      onClose()
      onSaved(updated)
    }
  }

  const roleBadge = USER_ROLE_BADGES[userDetails?.role ?? UserRoleValues.Attendee]
  const isBlocked = loadingUser || Boolean(loadUserError) || !userDetails

  return (
    <Modal
      open={open}
      title={mode === 'edit' ? 'Edit User' : 'User Details'}
      onClose={handleClose}
      size="lg"
      showFooter={mode === 'edit'}
      cancelLabel="Back to Details"
      onCancel={() => {
        if (userDetails) {
          setValues(fromUserDetails(userDetails))
          setErrors({})
          resetSaveRequest()
        }
        onModeChange('view')
      }}
      submitFormId="edit-user-form"
      submitLabel="Save Changes"
      submitDisabled={isBlocked}
      submitLoading={submitting}
      submitLoadingText="Saving..."
    >
      {loadingUser ? (
        <Spinner centered size="lg" label="Loading user details..." />
      ) : loadUserError ? (
        <div className="space-y-3">
          <Alert variant="error">{`Failed to load user details: ${loadUserError}`}</Alert>
          {userId && (
            <Button variant="secondary" size="sm" onClick={() => fetchDetails(userId)}>
              Retry
            </Button>
          )}
        </div>
      ) : userDetails && mode === 'view' ? (
        <div className="space-y-5">
          <div className="flex flex-wrap items-start justify-between gap-3 border-b border-slate-200 pb-4">
            <div>
              <div className="flex items-center gap-2">
                <h3 className="m-0 text-lg font-semibold text-slate-900">
                  {userDetails.fullName}
                </h3>
                {isSelf && (
                  <span className="rounded-full bg-slate-100 px-2 py-0.5 text-xs font-medium text-slate-600">
                    You
                  </span>
                )}
              </div>
              <p className="m-0 mt-0.5 text-sm text-slate-500">{userDetails.email}</p>
            </div>
            <div className="flex items-center gap-2">
              <span
                className={`inline-flex rounded-full px-2.5 py-0.5 text-xs font-medium ${roleBadge.className}`}
              >
                {roleBadge.label}
              </span>
              <span
                className={`inline-flex rounded-full px-2.5 py-0.5 text-xs font-medium ${
                  userDetails.isActive
                    ? 'bg-emerald-50 text-emerald-700'
                    : 'bg-slate-100 text-slate-700'
                }`}
              >
                {userDetails.isActive ? 'Active' : 'Inactive'}
              </span>
            </div>
          </div>

          <dl className="grid grid-cols-1 gap-4 text-sm sm:grid-cols-2">
            <div>
              <dt className="text-xs font-medium text-slate-500">
                Phone number
              </dt>
              <dd className="mt-1 text-slate-900">{userDetails.phoneNumber?.trim() || '—'}</dd>
            </div>
            <div>
              <dt className="text-xs font-medium text-slate-500">
                Joined
              </dt>
              <dd className="mt-1 text-slate-900">{formatDateTime(userDetails.createdAt)}</dd>
            </div>
            <div>
              <dt className="text-xs font-medium text-slate-500">
                Last modified
              </dt>
              <dd className="mt-1 text-slate-900">
                {formatDateTime(userDetails.lastModifiedAt)}
              </dd>
            </div>
            <div>
              <dt className="text-xs font-medium text-slate-500">
                Activity
              </dt>
              <dd className="mt-1 text-slate-900">
                {userDetails.organizedEventsCount ?? 0} organized events ·{' '}
                {userDetails.registrationsCount ?? 0} registrations
              </dd>
            </div>
          </dl>
        </div>
      ) : userDetails ? (
        <form id="edit-user-form" onSubmit={handleSubmit} noValidate className="space-y-4">
          {submitError && <Alert variant="error">{submitError}</Alert>}

          <div className="flex flex-wrap items-center justify-between gap-2 rounded-md border border-slate-200 bg-slate-50 px-3 py-2 text-sm">
            <span className="text-slate-600">{userDetails.email}</span>
            <span
              className={`inline-flex rounded-full px-2.5 py-0.5 text-xs font-medium ${
                userDetails.isActive
                  ? 'bg-emerald-50 text-emerald-700'
                  : 'bg-slate-200 text-slate-700'
              }`}
            >
              {userDetails.isActive ? 'Active' : 'Inactive'}
            </span>
          </div>

          <InputField
            label="Full Name"
            placeholder="e.g. Jane Doe"
            required
            maxLength={150}
            value={values.fullName}
            onChange={(e) => handleFieldChange('fullName', e.target.value)}
            error={errors.fullName}
          />

          <InputField
            label="Phone Number"
            type="tel"
            placeholder="e.g. +1 (555) 123-4567"
            maxLength={30}
            value={values.phoneNumber}
            onChange={(e) => handleFieldChange('phoneNumber', e.target.value)}
            error={errors.phoneNumber}
          />

          <SelectField
            label="Role"
            required
            options={USER_ROLE_OPTIONS}
            value={String(values.role)}
            disabled={isSelf}
            hint={isSelf ? 'Administrators cannot demote their own role.' : undefined}
            onChange={(e) => handleFieldChange('role', Number(e.target.value) as UserRole)}
            error={errors.role}
          />
        </form>
      ) : null}
    </Modal>
  )
}
