import { useCallback, useState, type FormEvent } from 'react'
import { useApiRequest } from '../../hooks/useApiRequest'
import { useAuth } from '../../hooks/useAuth'
import { useToast } from '../../hooks/useToast'
import type { AuthResponse, LoginRequest } from '../../types/api.types'
import { Alert, Button, InputField, Modal } from '../ui'
import {
  INITIAL_LOGIN_FORM_VALUES,
  toLoginRequest,
  validateLoginForm,
  type LoginFormErrors,
  type LoginFormValues,
} from './loginForm'

interface LoginModalProps {
  open: boolean
  onClose: () => void
}

export function LoginModal({ open, onClose }: LoginModalProps) {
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

  const resetForm = useCallback(() => {
    setValues(INITIAL_LOGIN_FORM_VALUES)
    setErrors({})
    resetSubmit()
  }, [resetSubmit])

  const handleClose = useCallback(() => {
    if (submitting) return
    resetForm()
    onClose()
  }, [submitting, resetForm, onClose])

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
      resetForm()
      onClose()
    }
  }

  return (
    <Modal
      open={open}
      title="Log In"
      onClose={handleClose}
      closeDisabled={submitting}
      footer={
        <>
          <Button variant="secondary" onClick={handleClose} disabled={submitting}>
            Cancel
          </Button>
          <Button
            type="submit"
            form="login-form"
            variant="primary"
            loading={submitting}
            loadingText="Logging in..."
          >
            Log In
          </Button>
        </>
      }
    >
      <form id="login-form" onSubmit={handleSubmit} noValidate className="space-y-4">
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
      </form>
    </Modal>
  )
}
