import type { ReactNode } from 'react'

export type BadgeTone =
  | 'neutral'
  | 'primary'
  | 'admin'
  | 'success'
  | 'warning'
  | 'danger'
  | 'muted'

interface BadgeProps {
  tone?: BadgeTone
  dot?: boolean
  className?: string
  children: ReactNode
}

const TONE_CLASSES: Record<BadgeTone, string> = {
  neutral:
    'bg-neutral-soft text-ink dark:bg-neutral-soft-dark dark:text-ink-dark',
  primary:
    'bg-primary-soft text-primary dark:bg-primary-soft-dark dark:text-primary-dark',
  admin:
    'bg-admin-soft text-admin dark:bg-admin-soft-dark dark:text-admin-dark',
  success:
    'bg-ok-soft text-ok dark:bg-ok-soft-dark dark:text-ok-dark',
  warning:
    'bg-amber-50 text-amber-800 ring-1 ring-inset ring-amber-200/80 dark:bg-amber-500/15 dark:text-amber-300 dark:ring-amber-400/25',
  danger:
    'bg-red-50 text-red-700 ring-1 ring-inset ring-red-200/80 dark:bg-danger-dark/15 dark:text-danger-dark dark:ring-danger-dark/25',
  muted:
    'bg-neutral-soft text-muted dark:bg-neutral-soft-dark dark:text-muted-dark',
}

const DOT_CLASSES: Record<BadgeTone, string> = {
  neutral: 'bg-ink dark:bg-ink-dark',
  primary: 'bg-primary dark:bg-primary-dark',
  admin: 'bg-admin dark:bg-admin-dark',
  success: 'bg-ok dark:bg-ok-dark',
  warning: 'bg-amber-500 dark:bg-amber-400',
  danger: 'bg-red-600 dark:bg-danger-dark',
  muted: 'bg-muted dark:bg-muted-dark',
}

export function Badge({
  tone = 'neutral',
  dot = false,
  className = '',
  children,
}: BadgeProps) {
  return (
    <span
      className={`inline-flex items-center gap-1.5 rounded-full px-2.5 py-0.5 text-xs font-medium ${TONE_CLASSES[tone]} ${className}`.trim()}
    >
      {dot && (
        <span
          aria-hidden="true"
          className={`h-1.5 w-1.5 rounded-full ${DOT_CLASSES[tone]}`}
        />
      )}
      {children}
    </span>
  )
}
