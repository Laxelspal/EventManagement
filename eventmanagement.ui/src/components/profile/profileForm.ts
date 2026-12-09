import type {
  UpdateUserProfileRequest,
  UserDetails,
} from '../../types/api.types'
import {
  validateFullName,
  validatePhoneNumber,
} from '../auth/authValidation'

export interface ProfileFormValues {
  fullName: string
  phoneNumber: string
}

export type ProfileFormErrors = Partial<Record<keyof ProfileFormValues, string>>

export function toProfileFormValues(user: UserDetails): ProfileFormValues {
  return {
    fullName: user.fullName ?? '',
    phoneNumber: user.phoneNumber ?? '',
  }
}

export function validateProfileForm(
  values: ProfileFormValues,
): ProfileFormErrors {
  const errors: ProfileFormErrors = {}

  const fullNameError = validateFullName(values.fullName)
  if (fullNameError) {
    errors.fullName = fullNameError
  }

  const phoneError = validatePhoneNumber(values.phoneNumber)
  if (phoneError) {
    errors.phoneNumber = phoneError
  }

  return errors
}

export function hasProfileChanges(
  values: ProfileFormValues,
  original: UserDetails,
): boolean {
  const currentName = values.fullName.trim()
  const originalName = (original.fullName ?? '').trim()
  const currentPhone = values.phoneNumber.trim()
  const originalPhone = (original.phoneNumber ?? '').trim()

  return currentName !== originalName || currentPhone !== originalPhone
}

export function toUpdateProfileRequest(
  values: ProfileFormValues,
): UpdateUserProfileRequest {
  const phoneNumber = values.phoneNumber.trim()
  return {
    fullName: values.fullName.trim(),
    phoneNumber: phoneNumber ? phoneNumber : null,
  }
}
