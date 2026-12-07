import { useEffect, type ReactNode } from 'react'
import { Button } from './Button'
import styles from './ui.module.css'

interface ModalProps {
  open: boolean
  title: string
  onClose: () => void
  children: ReactNode
  footer?: ReactNode
  size?: 'md' | 'lg'
  closeDisabled?: boolean
}

export function Modal({
  open,
  title,
  onClose,
  children,
  footer,
  size = 'md',
  closeDisabled = false,
}: ModalProps) {
  useEffect(() => {
    if (!open) return

    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape' && !closeDisabled) {
        onClose()
      }
    }

    window.addEventListener('keydown', handleKeyDown)
    return () => window.removeEventListener('keydown', handleKeyDown)
  }, [open, onClose, closeDisabled])

  if (!open) return null

  return (
    <div
      className={styles.modalBackdrop}
      role="presentation"
      onClick={(event) => {
        if (event.target === event.currentTarget && !closeDisabled) {
          onClose()
        }
      }}
    >
      <div
        className={`${styles.modalDialog} ${size === 'lg' ? styles.modalDialogLg : ''}`}
        role="dialog"
        aria-modal="true"
        aria-label={title}
      >
        <div className={styles.modalHeader}>
          <h2 className={styles.modalTitle}>{title}</h2>
          <Button
            variant="ghost"
            size="sm"
            className={styles.modalCloseButton}
            onClick={onClose}
            disabled={closeDisabled}
            aria-label="Close modal"
          >
            ×
          </Button>
        </div>
        <div className={styles.modalBody}>{children}</div>
        {footer && <div className={styles.modalFooter}>{footer}</div>}
      </div>
    </div>
  )
}
