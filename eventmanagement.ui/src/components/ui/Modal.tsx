import { useEffect, type ReactNode } from 'react'
import { Button, type ButtonVariant } from './Button'
import { Icon } from './Icon'

export interface ModalProps {
  open: boolean
  title: string
  onClose: () => void
  children: ReactNode
  size?: 'md' | 'lg'
  closeDisabled?: boolean
  showFooter?: boolean
  footer?: ReactNode
  submitLabel?: string
  submitVariant?: ButtonVariant
  submitFormId?: string
  onSubmit?: () => void
  submitLoading?: boolean
  submitLoadingText?: string
  submitDisabled?: boolean
  cancelLabel?: string
  onCancel?: () => void
}

export function Modal({
  open,
  title,
  onClose,
  children,
  size = 'md',
  closeDisabled = false,
  showFooter,
  footer,
  submitLabel = 'Submit',
  submitVariant = 'primary',
  submitFormId,
  onSubmit,
  submitLoading = false,
  submitLoadingText = 'Submitting...',
  submitDisabled = false,
  cancelLabel,
  onCancel,
}: ModalProps) {
  const isCloseDisabled = closeDisabled || submitLoading

  useEffect(() => {
    if (!open) return

    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape' && !isCloseDisabled) {
        onClose()
      }
    }

    window.addEventListener('keydown', handleKeyDown)
    return () => window.removeEventListener('keydown', handleKeyDown)
  }, [open, onClose, isCloseDisabled])

  if (!open) return null

  const hasSubmitAction = Boolean(submitFormId || onSubmit)
  const shouldRenderFooter =
    showFooter ?? Boolean(footer || hasSubmitAction || cancelLabel)

  const handleCancel = onCancel ?? onClose

  return (
    <div
      className="fixed inset-0 z-[900] flex items-center justify-center bg-slate-900/50 p-4 dark:bg-page-dark/70"
      role="presentation"
      onClick={(event) => {
        if (event.target === event.currentTarget && !isCloseDisabled) {
          onClose()
        }
      }}
    >
      <div
        className={`flex max-h-[calc(100vh-32px)] w-full flex-col overflow-hidden rounded-xl border border-line bg-surface shadow-xl dark:border-line-dark dark:bg-surface-dark ${
          size === 'lg' ? 'max-w-[720px]' : 'max-w-[520px]'
        }`}
        role="dialog"
        aria-modal="true"
        aria-label={title}
      >
        <div className="flex items-center justify-between gap-3 border-b border-line px-5 py-3.5 dark:border-line-dark">
          <h2 className="m-0 text-base font-semibold text-ink dark:text-ink-dark">
            {title}
          </h2>
          <Button
            variant="ghost"
            size="sm"
            className="h-9 w-9 shrink-0 rounded-lg p-0 text-muted hover:enabled:text-ink dark:text-muted-dark dark:hover:enabled:text-ink-dark"
            onClick={onClose}
            disabled={isCloseDisabled}
            aria-label="Close modal"
            title="Close"
          >
            <Icon name="x" size={20} />
          </Button>
        </div>

        <div className="overflow-y-auto px-5 py-4">{children}</div>

        {shouldRenderFooter && (
          <div className="flex flex-wrap items-center justify-end gap-2 border-t border-line bg-head px-5 py-3 dark:border-line-dark dark:bg-head-dark">
            {footer ?? (
              <>
                {cancelLabel && (
                  <Button
                    variant="secondary"
                    onClick={handleCancel}
                    disabled={submitLoading}
                  >
                    {cancelLabel}
                  </Button>
                )}
                {hasSubmitAction && (
                  <Button
                    type={submitFormId ? 'submit' : 'button'}
                    form={submitFormId}
                    variant={submitVariant}
                    disabled={submitDisabled}
                    loading={submitLoading}
                    loadingText={submitLoadingText}
                    onClick={submitFormId ? undefined : onSubmit}
                  >
                    {submitLabel}
                  </Button>
                )}
              </>
            )}
          </div>
        )}
      </div>
    </div>
  )
}
