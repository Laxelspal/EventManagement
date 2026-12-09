import { useEffect, useState, type FormEvent } from 'react'
import { useApiRequest } from '../../hooks/useApiRequest'
import { useAuth } from '../../hooks/useAuth'
import { useToast } from '../../hooks/useToast'
import type { AuthResponse, LoginRequest } from '../../types/api.types'
import { Alert, Button, InputField } from '../ui'
import {
  INITIAL_LOGIN_FORM_VALUES,
  toLoginRequest,
  validateLoginForm,
  type LoginFormErrors,
  type LoginFormValues,
} from './loginForm'

export interface LoginAuthFormProps {
  formId?: string
  showSubmitButton?: boolean
  submitLabel?: string
  submitLoadingText?: string
  onSuccess?: (auth: AuthResponse) => void
  onSubmittingChange?: (submitting: boolean) => void
}

export function LoginAuthForm({
  formId = 'login-form',
  showSubmitButton = true,
  submitLabel = 'Log In',
  submitLoadingText = 'Logging in...',
  onSuccess,
  onSubmittingChange,
}: LoginAuthFormProps) {
  const { login } = useAuth()
  const { showToast } = useToast()

  const [values, setValues] = useState<LoginFormValues>(INITIAL_LOGIN_FORM_VALUES)
  const [errors, setErrors] = useState<LoginFormErrors>({})

  const {
    loading: submitting,
    error: submitError,
    execute: submitLogin,
    reset: resetSubmit,
  } = useApiRequest<AuthResponse, [LoginRequest]>((_, payload) => login(payload))

  useEffect(() => {
    onSubmittingChange?.(submitting)
  }, [submitting, onSubmittingChange])

  const handleFieldChange = <K extends keyof LoginFormValues>(
    field: K,
    value: LoginFormValues[K],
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

    const validationErrors = validateLoginForm(values)
    if (Object.keys(validationErrors).length > 0) {
      setErrors(validationErrors)
      return
    }

    const auth = await submitLogin(toLoginRequest(values))
    if (auth) {
      showToast('Logged in successfully. Welcome back!', 'success')
      setValues(INITIAL_LOGIN_FORM_VALUES)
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
        placeholder="Enter your password"
        autoComplete="current-password"
        required
        maxLength={100}
        disabled={submitting}
        value={values.password}
        onChange={(e) => handleFieldChange('password', e.target.value)}
        error={errors.password}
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
