import { useCallback, useState } from 'react'
import { Modal } from '../ui'
import { LoginAuthForm } from './LoginAuthForm'

interface LoginModalProps {
  open: boolean
  onClose: () => void
}

export function LoginModal({ open, onClose }: LoginModalProps) {
  const [submitting, setSubmitting] = useState(false)

  const handleClose = useCallback(() => {
    if (submitting) return
    onClose()
  }, [submitting, onClose])

  const handleSuccess = useCallback(() => {
    setSubmitting(false)
    onClose()
  }, [onClose])

  return (
    <Modal
      open={open}
      title="Log In"
      onClose={handleClose}
      cancelLabel="Cancel"
      submitFormId="login-form"
      submitLabel="Log In"
      submitLoading={submitting}
      submitLoadingText="Logging in..."
    >
      <LoginAuthForm
        formId="login-form"
        showSubmitButton={false}
        onSuccess={handleSuccess}
        onSubmittingChange={setSubmitting}
      />
    </Modal>
  )
}
