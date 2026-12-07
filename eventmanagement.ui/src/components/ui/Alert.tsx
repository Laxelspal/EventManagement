import type { ReactNode } from 'react'
import styles from './ui.module.css'

export type AlertVariant = 'error' | 'warning' | 'success' | 'info'

interface AlertProps {
  variant?: AlertVariant
  children: ReactNode
  onDismiss?: () => void
}

const variantClassMap: Record<AlertVariant, string> = {
  error: styles.alertError,
  warning: styles.alertWarning,
  success: styles.alertSuccess,
  info: styles.alertInfo,
}

export function Alert({ variant = 'info', children, onDismiss }: AlertProps) {
  return (
    <div
      className={`${styles.alert} ${variantClassMap[variant]}`}
      role={variant === 'error' ? 'alert' : 'status'}
    >
      <div>{children}</div>
      {onDismiss && (
        <button
          type="button"
          className={styles.alertDismiss}
          onClick={onDismiss}
          aria-label="Dismiss message"
        >
          ×
        </button>
      )}
    </div>
  )
}
