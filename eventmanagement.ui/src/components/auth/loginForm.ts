import type { LoginRequest } from '../../types/api.types'
import { validateEmail } from './authValidation'

export interface LoginFormValues {
  email: string
  password: string
}

export type LoginFormErrors = Partial<Record<keyof LoginFormValues, string>>

export const INITIAL_LOGIN_FORM_VALUES: LoginFormValues = {
  email: '',
  password: '',
}

export function validateLoginForm(values: LoginFormValues): LoginFormErrors {
  const errors: LoginFormErrors = {}

  const emailError = validateEmail(values.email)
  if (emailError) {
    errors.email = emailError
  }

  if (!values.password) {
    errors.password = 'Password is required.'
  } else if (values.password.length > 100) {
    errors.password = 'Password must be 100 characters or fewer.'
  }

  return errors
}

export function toLoginRequest(values: LoginFormValues): LoginRequest {
  return {
    email: values.email.trim(),
    password: values.password,
  }
}
