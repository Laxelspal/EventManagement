import { useEffect, useState, type FormEvent } from 'react'
import { useApiRequest } from '../../hooks/useApiRequest'
import { useAuth } from '../../hooks/useAuth'
import { useToast } from '../../hooks/useToast'
import type { AuthResponse, RegisterRequest } from '../../types/api.types'
import { Alert, Button, InputField } from '../ui'
import {
  INITIAL_REGISTER_FORM_VALUES,
  toRegisterRequest,
  validateRegisterForm,
  type RegisterFormErrors,
  type RegisterFormValues,
} from './registerForm'

export interface RegisterAuthFormProps {
  formId?: string
  showSubmitButton?: boolean
  submitLabel?: string
  submitLoadingText?: string
  onSuccess?: (auth: AuthResponse) => void
  onSubmittingChange?: (submitting: boolean) => void
}

export function RegisterAuthForm({
  formId = 'register-form',
  showSubmitButton = true,
  submitLabel = 'Create Account',
  submitLoadingText = 'Creating account...',
  onSuccess,
  onSubmittingChange,
}: RegisterAuthFormProps) {
  const { register } = useAuth()
  const { showToast } = useToast()

  const [values, setValues] = useState<RegisterFormValues>(INITIAL_REGISTER_FORM_VALUES)
  const [errors, setErrors] = useState<RegisterFormErrors>({})

  const {
    loading: submitting,
    error: submitError,
    execute: submitRegistration,
    reset: resetSubmit,
  } = useApiRequest<AuthResponse, [RegisterRequest]>((_, payload) => register(payload))

  useEffect(() => {
    onSubmittingChange?.(submitting)
  }, [submitting, onSubmittingChange])

  const handleFieldChange = <K extends keyof RegisterFormValues>(
    field: K,
    value: RegisterFormValues[K],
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

    const validationErrors = validateRegisterForm(values)
    if (Object.keys(validationErrors).length > 0) {
      setErrors(validationErrors)
      return
    }

    const auth = await submitRegistration(toRegisterRequest(values))
    if (auth) {
      showToast('Registration successful! Welcome.', 'success')
      setValues(INITIAL_REGISTER_FORM_VALUES)
      setErrors({})
      resetSubmit()
      onSuccess?.(auth)
    }
  }

  return (
    <form id={formId} onSubmit={handleSubmit} noValidate className="space-y-4">
      {submitError && (
        <Alert variant="error" onDismiss={resetSubmit}>
          {submitError}
        </Alert>
      )}

      <InputField
        label="Full Name"
        type="text"
        placeholder="e.g. Jane Doe"
        autoComplete="name"
        required
        maxLength={150}
        disabled={submitting}
        value={values.fullName}
        onChange={(e) => handleFieldChange('fullName', e.target.value)}
        error={errors.fullName}
      />

      <InputField
        label="Email"
        type="email"
        placeholder="you@example.com"
        autoComplete="email"
        required
        maxLength={256}
        disabled={submitting}
        value={values.email}
        onChange={(e) => handleFieldChange('email', e.target.value)}
        error={errors.email}
      />

      <InputField
        label="Password"
        type="password"
        placeholder="Enter a strong password"
        autoComplete="new-password"
        required
        maxLength={100}
        disabled={submitting}
        value={values.password}
        onChange={(e) => handleFieldChange('password', e.target.value)}
        error={errors.password}
        hint="At least 8 characters with uppercase, lowercase, a number, and a special character."
      />

      <InputField
        label="Confirm Password"
        type="password"
        placeholder="Re-enter your password"
        autoComplete="new-password"
        required
        maxLength={100}
        disabled={submitting}
        value={values.confirmPassword}
        onChange={(e) => handleFieldChange('confirmPassword', e.target.value)}
        error={errors.confirmPassword}
      />

      <InputField
        label="Phone Number"
        type="tel"
        placeholder="Optional (e.g. +1 555-123-4567)"
        autoComplete="tel"
        maxLength={30}
        disabled={submitting}
        value={values.phoneNumber}
        onChange={(e) => handleFieldChange('phoneNumber', e.target.value)}
        error={errors.phoneNumber}
      />

      {showSubmitButton && (
        <Button
          type="submit"
          variant="primary"
          loading={submitting}
          loadingText={submitLoadingText}
          className="mt-2 w-full"
        >
          {submitLabel}
        </Button>
      )}
    </form>
  )
}
