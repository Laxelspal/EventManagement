import {
  UserRoleValues,
  type UpdateUserProfileRequest,
  type UserDetails,
  type UserRole,
} from '../../types/api.types'
import type { SelectOption } from '../ui'

export interface UserFormValues {
  fullName: string
  phoneNumber: string
  role: UserRole
}

export type UserFormErrors = Partial<Record<keyof UserFormValues, string>>

export const INITIAL_USER_FORM_VALUES: UserFormValues = {
  fullName: '',
  phoneNumber: '',
  role: UserRoleValues.Attendee,
}

export const USER_ROLE_OPTIONS: SelectOption[] = [
  { value: String(UserRoleValues.Attendee), label: 'Attendee' },
  { value: String(UserRoleValues.Organizer), label: 'Organizer' },
  { value: String(UserRoleValues.Admin), label: 'Admin' },
]

export const USER_ROLE_BADGES: Record<number, { label: string; className: string }> = {
  [UserRoleValues.Attendee]: {
    label: 'Attendee',
    className: 'bg-slate-100 text-slate-700',
  },
  [UserRoleValues.Organizer]: {
    label: 'Organizer',
    className: 'bg-blue-50 text-blue-700',
  },
  [UserRoleValues.Admin]: {
    label: 'Admin',
    className: 'bg-purple-50 text-purple-700',
  },
}

const VALID_ROLES = new Set<number>(Object.values(UserRoleValues))
const PHONE_ALLOWED_REGEX = /^[+\d\s().-]+$/

export function fromUserDetails(user: UserDetails): UserFormValues {
  return {
    fullName: user.fullName ?? '',
    phoneNumber: user.phoneNumber ?? '',
    role: user.role ?? UserRoleValues.Attendee,
  }
}

export function validateUserForm(values: UserFormValues): UserFormErrors {
  const errors: UserFormErrors = {}

  const fullName = values.fullName.trim()
  if (!fullName) {
    errors.fullName = 'Full name is required.'
  } else if (fullName.length < 2) {
    errors.fullName = 'Full name must be at least 2 characters.'
  } else if (fullName.length > 150) {
    errors.fullName = 'Full name must be 150 characters or fewer.'
  }

  const phone = values.phoneNumber.trim()
  if (phone) {
    const digitCount = phone.replace(/\D/g, '').length
    if (phone.length > 30) {
      errors.phoneNumber = 'Phone number must be 30 characters or fewer.'
    } else if (!PHONE_ALLOWED_REGEX.test(phone) || digitCount < 7) {
      errors.phoneNumber = 'Please enter a valid phone number.'
    }
  }

  if (!VALID_ROLES.has(values.role)) {
    errors.role = 'Please select a valid user role.'
  }

  return errors
}

export function toUpdateUserProfileRequest(values: UserFormValues): UpdateUserProfileRequest {
  const phoneNumber = values.phoneNumber.trim()
  return {
    fullName: values.fullName.trim(),
    phoneNumber: phoneNumber ? phoneNumber : null,
    role: values.role,
  }
}
