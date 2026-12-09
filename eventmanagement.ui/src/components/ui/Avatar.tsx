export type AvatarTone = 'neutral' | 'primary' | 'admin'
export type AvatarSize = 'sm' | 'md' | 'lg'

interface AvatarProps {
  name?: string | null
  email?: string | null
  tone?: AvatarTone
  size?: AvatarSize
  className?: string
}

const SIZE_CLASSES: Record<AvatarSize, string> = {
  sm: 'h-7 w-7 text-[11px]',
  md: 'h-9 w-9 text-xs',
  lg: 'h-11 w-11 text-sm',
}

const TONE_CLASSES: Record<AvatarTone, string> = {
  neutral:
    'bg-neutral-soft text-ink dark:bg-neutral-soft-dark dark:text-ink-dark',
  primary:
    'bg-primary-soft text-primary dark:bg-primary-soft-dark dark:text-primary-dark',
  admin:
    'bg-admin-soft text-admin dark:bg-admin-soft-dark dark:text-admin-dark',
}

function getInitials(name?: string | null, email?: string | null): string {
  const trimmedName = name?.trim()
  if (trimmedName) {
    const parts = trimmedName.split(/\s+/).filter(Boolean)
    if (parts.length >= 2) {
      return `${parts[0][0]}${parts[parts.length - 1][0]}`.toUpperCase()
    }
    return trimmedName.slice(0, 2).toUpperCase()
  }

  const trimmedEmail = email?.trim()
  if (trimmedEmail) {
    return trimmedEmail.slice(0, 2).toUpperCase()
  }

  return 'U'
}

export function Avatar({
  name,
  email,
  tone = 'neutral',
  size = 'md',
  className = '',
}: AvatarProps) {
  return (
    <span
      aria-hidden="true"
      className={`inline-flex shrink-0 select-none items-center justify-center rounded-full font-semibold ${SIZE_CLASSES[size]} ${TONE_CLASSES[tone]} ${className}`.trim()}
    >
      {getInitials(name, email)}
    </span>
  )
}
