import { useCallback, useState } from 'react'
import { Modal } from '../ui'
import { RegisterAuthForm } from './RegisterAuthForm'

interface RegisterModalProps {
  open: boolean
  onClose: () => void
}

export function RegisterModal({ open, onClose }: RegisterModalProps) {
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
      title="Create an Account"
      onClose={handleClose}
      cancelLabel="Cancel"
      submitFormId="register-form"
      submitLabel="Create Account"
      submitLoading={submitting}
      submitLoadingText="Creating account..."
    >
      <RegisterAuthForm
        formId="register-form"
        showSubmitButton={false}
        onSuccess={handleSuccess}
        onSubmittingChange={setSubmitting}
      />
    </Modal>
  )
}
