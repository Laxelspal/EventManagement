import { useEffect, useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { DEFAULT_USER_IMAGE } from '../assets/defaultImages'
import {
  hasProfileChanges,
  toProfileFormValues,
  toUpdateProfileRequest,
  validateProfileForm,
  type ProfileFormErrors,
  type ProfileFormValues,
} from '../components/profile/profileForm'
import {
  Alert,
  Badge,
  Button,
  EmptyState,
  InputField,
  Spinner,
  type BadgeTone,
} from '../components/ui'
import { useApiRequest } from '../hooks/useApiRequest'
import { useAuth } from '../hooks/useAuth'
import { useToast } from '../hooks/useToast'
import { toApiError } from '../services/api/apiClient'
import { usersService } from '../services/users.service'
import { UserRoleValues, type UserDetails } from '../types/api.types'

const ROLE_BADGES: Record<number, { label: string; tone: BadgeTone }> = {
  [UserRoleValues.Attendee]: {
    label: 'Attendee',
    tone: 'neutral',
  },
  [UserRoleValues.Organizer]: {
    label: 'Organizer',
    tone: 'primary',
  },
  [UserRoleValues.Admin]: {
    label: 'Admin',
    tone: 'primary',
  },
}

const PROFILE_CARD_CLASS =
  'rounded-2xl border border-line bg-surface p-6 shadow-xs transition-colors dark:border-line-dark dark:bg-surface-dark sm:p-7'

const PROFILE_INPUT_CLASS =
  'rounded-lg border-line bg-surface px-3 py-2 text-sm text-ink placeholder:text-muted transition-colors focus:border-primary focus:ring-3 focus:ring-primary/15 disabled:bg-head disabled:text-muted dark:border-line-dark dark:bg-page-dark dark:text-ink-dark dark:placeholder:text-muted-dark dark:focus:border-primary-dark dark:focus:ring-primary-dark/20 dark:disabled:bg-head-dark dark:disabled:text-muted-dark'

function getInitials(fullName?: string | null, email?: string | null): string {
  const source = fullName?.trim() || email?.trim() || '?'
  const parts = source.split(/\s+/).filter(Boolean)
  if (parts.length >= 2) {
    return `${parts[0][0]}${parts[parts.length - 1][0]}`.toUpperCase()
  }
  return source.slice(0, 2).toUpperCase()
}

function formatDateTime(value?: string | null): string {
  if (!value) return '—'
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return '—'
  return date.toLocaleDateString(undefined, {
    year: 'numeric',
    month: 'long',
    day: 'numeric',
  })
}

export function ProfilePage() {
  const { user, hasRole, refreshUser } = useAuth()
  const { showToast } = useToast()

  const [profile, setProfile] = useState<UserDetails | null>(null)
  const [formValues, setFormValues] = useState<ProfileFormValues>({
    fullName: '',
    phoneNumber: '',
  })
  const [formErrors, setFormErrors] = useState<ProfileFormErrors>({})
  const [loadError, setLoadError] = useState<string | null>(null)
  const [reloadKey, setReloadKey] = useState(0)
  const [resolvedKey, setResolvedKey] = useState<string | null>(null)
  const [failedPhotoSrc, setFailedPhotoSrc] = useState<string | null>(null)

  const userId = user?.id ?? null
  const requestKey = `${userId ?? 'none'}:${reloadKey}`
  const loading = Boolean(userId) && resolvedKey !== requestKey

  const {
    loading: saving,
    error: saveError,
    execute: saveProfile,
    reset: resetSaveError,
  } = useApiRequest<UserDetails, [string, ProfileFormValues]>(
    (signal, id, values) =>
      usersService.updateProfile(id, toUpdateProfileRequest(values), signal),
  )

  useEffect(() => {
    if (!userId) return

    const controller = new AbortController()

    const fetchProfile = async () => {
      try {
        const data = await usersService.getById(userId, controller.signal)
        if (!controller.signal.aborted) {
          setProfile(data)
          setFormValues(toProfileFormValues(data))
          setFormErrors({})
          setLoadError(null)
          setResolvedKey(requestKey)
        }
      } catch (err: unknown) {
        const apiError = toApiError(err)
        if (apiError.isCanceled || controller.signal.aborted) return
        setLoadError(apiError.message)
        setResolvedKey(requestKey)
      }
    }

    void fetchProfile()

    return () => {
      controller.abort()
    }
  }, [userId, requestKey])

  if (loading) {
    return (
      <div className="mx-auto max-w-5xl py-16">
        <Spinner size="lg" label="Loading your profile..." />
      </div>
    )
  }

  if (loadError) {
    return (
      <div className="mx-auto max-w-5xl space-y-4">
        <Alert variant="error">{loadError}</Alert>
        <Button
          variant="secondary"
          onClick={() => setReloadKey((prev) => prev + 1)}
        >
          Retry
        </Button>
      </div>
    )
  }

  if (!profile) {
    return (
      <div className="mx-auto max-w-5xl">
        <EmptyState
          title="Profile unavailable"
          description="We could not find your account details."
        />
      </div>
    )
  }

  const isDirty = hasProfileChanges(formValues, profile)
  const roleBadge =
    ROLE_BADGES[profile.role ?? UserRoleValues.Attendee] ??
    ROLE_BADGES[UserRoleValues.Attendee]
  const canManageEvents = hasRole(
    UserRoleValues.Organizer,
    UserRoleValues.Admin,
  )

  const handleFieldChange = (field: keyof ProfileFormValues, value: string) => {
    setFormValues((prev) => ({ ...prev, [field]: value }))
    if (formErrors[field]) {
      setFormErrors((prev) => ({ ...prev, [field]: undefined }))
    }
    if (saveError) {
      resetSaveError()
    }
  }

  const handleReset = () => {
    setFormValues(toProfileFormValues(profile))
    setFormErrors({})
    resetSaveError()
  }

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault()
    if (!userId || saving) return

    const errors = validateProfileForm(formValues)
    if (Object.keys(errors).length > 0) {
      setFormErrors(errors)
      return
    }

    const updated = await saveProfile(userId, formValues)
    if (updated) {
      setProfile(updated)
      setFormValues(toProfileFormValues(updated))
      setFormErrors({})
      await refreshUser()
      showToast('Profile updated successfully.', 'success')
    }
  }

  const profilePhotoSrc =
    profile.profileImageUrl?.trim() || DEFAULT_USER_IMAGE
  const showProfilePhoto = Boolean(
    profilePhotoSrc && failedPhotoSrc !== profilePhotoSrc,
  )

  return (
    <div className="mx-auto max-w-5xl space-y-6">
      <div
        className={`flex flex-col gap-5 sm:flex-row sm:items-center sm:justify-between ${PROFILE_CARD_CLASS}`}
      >
        <div className="flex items-center gap-4">
          {showProfilePhoto ? (
            <img
              src={profilePhotoSrc}
              alt={
                profile.fullName
                  ? `${profile.fullName} profile photo`
                  : 'User profile photo'
              }
              onError={() => setFailedPhotoSrc(profilePhotoSrc)}
              className="h-14 w-14 shrink-0 rounded-2xl object-cover ring-1 ring-inset ring-line dark:ring-line-dark"
            />
          ) : (
            <div
              className="flex h-14 w-14 shrink-0 items-center justify-center rounded-2xl bg-primary-soft text-lg font-semibold tracking-tight text-primary ring-1 ring-inset ring-primary/15 dark:bg-primary-soft-dark dark:text-primary-dark dark:ring-primary-dark/25"
              aria-hidden="true"
            >
              {getInitials(profile.fullName, profile.email)}
            </div>
          )}
          <div className="min-w-0 space-y-0.5">
            <h1 className="truncate text-xl font-semibold tracking-tight text-ink dark:text-ink-dark sm:text-2xl">
              {profile.fullName || 'Unnamed User'}
            </h1>
            <p className="truncate text-sm text-muted dark:text-muted-dark">
              {profile.email}
            </p>
          </div>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <Badge tone={roleBadge.tone} className="px-3 py-1">
            {roleBadge.label}
          </Badge>
          <Badge
            tone={profile.isActive ? 'success' : 'danger'}
            dot
            className="px-3 py-1"
          >
            {profile.isActive ? 'Active' : 'Inactive'}
          </Badge>
        </div>
      </div>

      <div className="grid grid-cols-1 gap-6 lg:grid-cols-3">
        <section className={`${PROFILE_CARD_CLASS} lg:col-span-2`}>
          <div className="mb-6 border-b border-line pb-4 dark:border-line-dark">
            <h2 className="text-base font-semibold tracking-tight text-ink dark:text-ink-dark">
              Personal Information
            </h2>
            <p className="mt-1 text-sm text-muted dark:text-muted-dark">
              Update your name and contact details. Changes take effect
              immediately across your account.
            </p>
          </div>

          <form onSubmit={handleSubmit} noValidate className="space-y-5">
            {saveError && <Alert variant="error">{saveError}</Alert>}

            <InputField
              label="Full Name"
              name="fullName"
              value={formValues.fullName}
              onChange={(e) => handleFieldChange('fullName', e.target.value)}
              error={formErrors.fullName}
              maxLength={150}
              required
              disabled={saving}
              autoComplete="name"
              className={PROFILE_INPUT_CLASS}
            />

            <InputField
              label="Phone Number"
              name="phoneNumber"
              type="tel"
              value={formValues.phoneNumber}
              onChange={(e) => handleFieldChange('phoneNumber', e.target.value)}
              error={formErrors.phoneNumber}
              hint="Optional. Include area or country code (e.g. +1 555-0100)."
              maxLength={30}
              disabled={saving}
              autoComplete="tel"
              className={PROFILE_INPUT_CLASS}
            />

            <InputField
              label="Email Address"
              name="email"
              type="email"
              value={profile.email ?? ''}
              disabled
              hint="Email address is linked to your login and cannot be changed here."
              className={PROFILE_INPUT_CLASS}
            />

            <div className="flex flex-wrap items-center justify-end gap-2.5 border-t border-line pt-5 dark:border-line-dark">
              <Button
                type="button"
                variant="secondary"
                onClick={handleReset}
                disabled={!isDirty || saving}
              >
                Reset
              </Button>
              <Button
                type="submit"
                variant="primary"
                loading={saving}
                disabled={!isDirty || saving}
              >
                Save Changes
              </Button>
            </div>
          </form>
        </section>

        <aside className="space-y-6 lg:col-span-1">
          <section className={PROFILE_CARD_CLASS}>
            <h2 className="mb-4 text-base font-semibold tracking-tight text-ink dark:text-ink-dark">
              Account Overview
            </h2>
            <dl className="divide-y divide-line text-sm dark:divide-line-dark">
              <div className="flex items-center justify-between py-2.5 first:pt-0 last:pb-0">
                <dt className="text-muted dark:text-muted-dark">Role</dt>
                <dd className="font-medium text-ink dark:text-ink-dark">
                  {roleBadge.label}
                </dd>
              </div>
              <div className="flex items-center justify-between py-2.5 first:pt-0 last:pb-0">
                <dt className="text-muted dark:text-muted-dark">Status</dt>
                <dd className="font-medium text-ink dark:text-ink-dark">
                  {profile.isActive ? 'Active' : 'Inactive'}
                </dd>
              </div>
              <div className="flex items-center justify-between py-2.5 first:pt-0 last:pb-0">
                <dt className="text-muted dark:text-muted-dark">Member Since</dt>
                <dd className="font-medium text-ink dark:text-ink-dark">
                  {formatDateTime(profile.createdAt)}
                </dd>
              </div>
              <div className="flex items-center justify-between py-2.5 first:pt-0 last:pb-0">
                <dt className="text-muted dark:text-muted-dark">Last Updated</dt>
                <dd className="font-medium text-ink dark:text-ink-dark">
                  {formatDateTime(profile.lastModifiedAt)}
                </dd>
              </div>
            </dl>
          </section>

          <section className={PROFILE_CARD_CLASS}>
            <h2 className="mb-4 text-base font-semibold tracking-tight text-ink dark:text-ink-dark">
              Activity Summary
            </h2>
            <div className="space-y-2.5">
              <Link
                to="/my-registrations"
                className="flex items-center justify-between rounded-xl border border-line bg-page px-4 py-3 text-sm no-underline transition-colors hover:border-primary/30 hover:bg-head hover:no-underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary dark:border-line-dark dark:bg-page-dark dark:hover:border-primary-dark/40 dark:hover:bg-head-dark dark:focus-visible:ring-primary-dark"
              >
                <span className="font-medium text-muted dark:text-muted-dark">
                  Registrations
                </span>
                <span className="inline-flex min-w-7 items-center justify-center rounded-full bg-surface px-2.5 py-0.5 text-xs font-semibold text-ink ring-1 ring-inset ring-line dark:bg-surface-dark dark:text-ink-dark dark:ring-line-dark">
                  {profile.registrationsCount ?? 0}
                </span>
              </Link>

              {canManageEvents && (
                <Link
                  to="/events"
                  className="flex items-center justify-between rounded-xl border border-line bg-page px-4 py-3 text-sm no-underline transition-colors hover:border-primary/30 hover:bg-head hover:no-underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary dark:border-line-dark dark:bg-page-dark dark:hover:border-primary-dark/40 dark:hover:bg-head-dark dark:focus-visible:ring-primary-dark"
                >
                  <span className="font-medium text-muted dark:text-muted-dark">
                    Organized Events
                  </span>
                  <span className="inline-flex min-w-7 items-center justify-center rounded-full bg-surface px-2.5 py-0.5 text-xs font-semibold text-ink ring-1 ring-inset ring-line dark:bg-surface-dark dark:text-ink-dark dark:ring-line-dark">
                    {profile.organizedEventsCount ?? 0}
                  </span>
                </Link>
              )}
            </div>
          </section>
        </aside>
      </div>
    </div>
  )
}
