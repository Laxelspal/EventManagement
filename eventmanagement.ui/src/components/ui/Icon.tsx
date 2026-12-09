import type { SVGProps } from 'react'

export type IconName =
  | 'search'
  | 'eye'
  | 'edit'
  | 'power'
  | 'check'
  | 'x'
  | 'chevronLeft'
  | 'chevronRight'
  | 'arrowUp'
  | 'arrowDown'
  | 'arrowLeft'
  | 'trash'
  | 'users'
  | 'alert'
  | 'refresh'

interface IconProps extends Omit<SVGProps<SVGSVGElement>, 'children'> {
  name: IconName
  size?: number
}

export function Icon({ name, size = 16, className = '', ...rest }: IconProps) {
  return (
    <svg
      width={size}
      height={size}
      viewBox="0 0 20 20"
      fill="none"
      stroke="currentColor"
      strokeWidth={1.75}
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      className={`shrink-0 ${className}`.trim()}
      {...rest}
    >
      {name === 'search' && (
        <>
          <circle cx="9" cy="9" r="5.5" />
          <path d="M13.5 13.5L17 17" />
        </>
      )}
      {name === 'eye' && (
        <>
          <path d="M2.25 10s2.8-5 7.75-5 7.75 5 7.75 5-2.8 5-7.75 5-7.75-5-7.75-5Z" />
          <circle cx="10" cy="10" r="2.25" />
        </>
      )}
      {name === 'edit' && (
        <>
          <path d="M13.75 3.25a2.12 2.12 0 0 1 3 3L7.25 15.75l-4 1 1-4 9.5-9.5Z" />
        </>
      )}
      {name === 'power' && (
        <>
          <path d="M10 3v6" />
          <path d="M6.25 5.25a5.5 5.5 0 1 0 7.5 0" />
        </>
      )}
      {name === 'check' && <path d="M4.5 10.5l3.5 3.5 7.5-8" />}
      {name === 'x' && (
        <>
          <path d="M5 5l10 10" />
          <path d="M15 5L5 15" />
        </>
      )}
      {name === 'chevronLeft' && <path d="M12.5 4.5L7 10l5.5 5.5" />}
      {name === 'chevronRight' && <path d="M7.5 4.5L13 10l-5.5 5.5" />}
      {name === 'arrowUp' && (
        <>
          <path d="M10 15.5v-11" />
          <path d="M5.75 8.75L10 4.5l4.25 4.25" />
        </>
      )}
      {name === 'arrowDown' && (
        <>
          <path d="M10 4.5v11" />
          <path d="M5.75 11.25L10 15.5l4.25-4.25" />
        </>
      )}
      {name === 'arrowLeft' && (
        <>
          <path d="M15.5 10h-11" />
          <path d="M8.75 5.75L4.5 10l4.25 4.25" />
        </>
      )}
      {name === 'trash' && (
        <>
          <path d="M3.75 5.5h12.5" />
          <path d="M8 5.5V4a1 1 0 0 1 1-1h2a1 1 0 0 1 1 1v1.5" />
          <path d="M5.5 5.5l.75 10.25a1.25 1.25 0 0 0 1.25 1.25h5a1.25 1.25 0 0 0 1.25-1.25L14.5 5.5" />
          <path d="M8.5 8.75v5" />
          <path d="M11.5 8.75v5" />
        </>
      )}
      {name === 'users' && (
        <>
          <circle cx="7.5" cy="7" r="2.75" />
          <path d="M2.5 16c.5-2.5 2.5-4 5-4s4.5 1.5 5 4" />
          <circle cx="13.75" cy="7.5" r="2" />
          <path d="M14 12.25c1.75.35 3 1.55 3.5 3.75" />
        </>
      )}
      {name === 'alert' && (
        <>
          <circle cx="10" cy="10" r="7.25" />
          <path d="M10 6.5v4" />
          <path d="M10 13.5h.01" />
        </>
      )}
      {name === 'refresh' && (
        <>
          <path d="M16 10a6 6 0 1 1-1.75-4.25L16 7.5" />
          <path d="M16 3.5v4h-4" />
        </>
      )}
    </svg>
  )
}
