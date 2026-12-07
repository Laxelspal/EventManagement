import type { ButtonHTMLAttributes } from 'react'

export type ButtonVariant = 'primary' | 'secondary' | 'danger' | 'ghost'
export type ButtonSize = 'md' | 'sm'

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: ButtonVariant
  size?: ButtonSize
  loading?: boolean
  loadingText?: string
}

const variantClasses: Record<ButtonVariant, string> = {
  primary: 'bg-blue-600 text-white hover:enabled:bg-blue-700',
  secondary: 'border-slate-200 bg-white text-slate-900 hover:enabled:bg-slate-100',
  danger: 'bg-red-600 text-white hover:enabled:bg-red-700',
  ghost: 'bg-transparent text-slate-500 hover:enabled:bg-slate-100 hover:enabled:text-slate-900',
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
  const classes = [
    'inline-flex items-center justify-center gap-1.5 rounded-md border border-transparent font-medium transition-colors',
    size === 'sm' ? 'px-2.5 py-[5px] text-[13px]' : 'px-3.5 py-2 text-sm',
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
