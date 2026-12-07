import type { RegisterRequest } from '../../types/api.types'
import { validateEmail } from './authValidation'

export interface RegisterFormValues {
  fullName: string
  email: string
  password: string
  confirmPassword: string
  phoneNumber: string
}

export type RegisterFormErrors = Partial<Record<keyof RegisterFormValues, string>>

export const INITIAL_REGISTER_FORM_VALUES: RegisterFormValues = {
  fullName: '',
  email: '',
  password: '',
  confirmPassword: '',
  phoneNumber: '',
}

const PHONE_ALLOWED_REGEX = /^[+\d\s().-]+$/

export function validateRegisterForm(values: RegisterFormValues): RegisterFormErrors {
  const errors: RegisterFormErrors = {}

  const fullName = values.fullName.trim()
  if (!fullName) {
    errors.fullName = 'Full name is required.'
  } else if (fullName.length < 2) {
    errors.fullName = 'Full name must be at least 2 characters.'
  } else if (fullName.length > 150) {
    errors.fullName = 'Full name must be 150 characters or fewer.'
  }

  const emailError = validateEmail(values.email)
  if (emailError) {
    errors.email = emailError
  }

  const password = values.password
  if (!password) {
    errors.password = 'Password is required.'
  } else if (password.length < 8) {
    errors.password = 'Password must be at least 8 characters.'
  } else if (password.length > 100) {
    errors.password = 'Password must be 100 characters or fewer.'
  } else if (
    !/[A-Z]/.test(password) ||
    !/[a-z]/.test(password) ||
    !/\d/.test(password) ||
    !/[^A-Za-z0-9]/.test(password)
  ) {
    errors.password =
      'Password must include uppercase, lowercase, a number, and a special character.'
  }

  if (!values.confirmPassword) {
    errors.confirmPassword = 'Confirm password is required.'
  } else if (values.confirmPassword !== password) {
    errors.confirmPassword = 'Password and confirmation password do not match.'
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

  return errors
}

export function toRegisterRequest(values: RegisterFormValues): RegisterRequest {
  const phoneNumber = values.phoneNumber.trim()
  return {
    fullName: values.fullName.trim(),
    email: values.email.trim(),
    password: values.password,
    confirmPassword: values.confirmPassword,
    phoneNumber: phoneNumber ? phoneNumber : null,
  }
}
