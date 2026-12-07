import type { ReactNode } from 'react'

export type AlertVariant = 'error' | 'warning' | 'success' | 'info'

interface AlertProps {
  variant?: AlertVariant
  children: ReactNode
  onDismiss?: () => void
}

const variantClassMap: Record<AlertVariant, string> = {
  error: 'border-red-200 bg-red-50 text-red-800',
  warning: 'border-amber-200 bg-amber-50 text-amber-800',
  success: 'border-green-200 bg-green-50 text-green-800',
  info: 'border-sky-200 bg-sky-50 text-sky-800',
}

export function Alert({ variant = 'info', children, onDismiss }: AlertProps) {
  return (
    <div
      className={`flex items-start justify-between gap-3 rounded-lg border px-3.5 py-3 text-[13px] ${variantClassMap[variant]}`}
      role={variant === 'error' ? 'alert' : 'status'}
    >
      <div>{children}</div>
      {onDismiss && (
        <button
          type="button"
          className="border-0 bg-transparent px-0.5 text-base leading-none text-current"
          onClick={onDismiss}
          aria-label="Dismiss message"
        >
          ×
        </button>
      )}
    </div>
  )
}
