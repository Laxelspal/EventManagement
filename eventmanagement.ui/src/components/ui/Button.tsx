import type { ButtonHTMLAttributes } from 'react'

export type ButtonVariant = 'primary' | 'secondary' | 'danger' | 'ghost' | 'icon'
export type ButtonSize = 'md' | 'sm'

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: ButtonVariant
  size?: ButtonSize
  loading?: boolean
  loadingText?: string
}

const variantClasses: Record<ButtonVariant, string> = {
  primary:
    'bg-primary text-surface hover:enabled:opacity-90 dark:bg-primary-dark dark:text-page-dark',
  secondary:
    'border-line bg-surface text-ink hover:enabled:bg-head dark:border-line-dark dark:bg-surface-dark dark:text-ink-dark dark:hover:enabled:bg-head-dark',
  danger:
    'bg-danger text-surface hover:enabled:opacity-90 dark:bg-danger-dark dark:text-page-dark',
  ghost:
    'bg-transparent text-muted hover:enabled:bg-neutral-soft hover:enabled:text-ink dark:text-muted-dark dark:hover:enabled:bg-neutral-soft-dark dark:hover:enabled:text-ink-dark',
  icon:
    'border-line bg-surface text-muted hover:enabled:bg-head hover:enabled:text-ink dark:border-line-dark dark:bg-surface-dark dark:text-muted-dark dark:hover:enabled:bg-head-dark dark:hover:enabled:text-ink-dark',
}

export function Button({
  variant = 'primary',
  size = 'md',
  loading = false,
  loadingText = 'Loading...',
  disabled,
  className = '',
  children,
  type = 'button',
  ...rest
}: ButtonProps) {
  const sizeClass =
    variant === 'icon'
      ? size === 'sm'
        ? 'h-8 w-8 p-0 text-sm'
        : 'h-9 w-9 p-0 text-sm'
      : size === 'sm'
        ? 'px-2.5 py-[5px] text-[13px]'
        : 'px-3.5 py-2 text-sm'

  const classes = [
    'inline-flex items-center justify-center gap-1.5 rounded-lg border border-transparent font-medium transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary dark:focus-visible:ring-primary-dark',
    sizeClass,
    variantClasses[variant],
    className,
  ]
    .filter(Boolean)
    .join(' ')

  return (
    <button type={type} className={classes} disabled={disabled || loading} {...rest}>
      {loading && (
        <span
          className="h-3.5 w-3.5 animate-spin rounded-full border-2 border-current border-t-transparent"
          aria-hidden="true"
        />
      )}
      {loading ? loadingText : children}
    </button>
  )
}
