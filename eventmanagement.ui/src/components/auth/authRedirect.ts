import type { Location } from 'react-router-dom'

export interface AuthRedirectState {
  from?: Pick<Location, 'pathname' | 'search' | 'hash'> | string
}

const AUTH_ROUTE_PREFIXES = ['/login', '/register']

function isAuthRoute(pathname: string): boolean {
  return AUTH_ROUTE_PREFIXES.some(
    (prefix) => pathname === prefix || pathname.startsWith(`${prefix}/`),
  )
}

function isSafeRelativePath(path: string): boolean {
  return path.startsWith('/') && !path.startsWith('//')
}

export function resolvePostAuthRedirect(
  state: unknown,
  fallback = '/events',
): string {
  if (!state || typeof state !== 'object' || !('from' in state)) {
    return fallback
  }

  const from = (state as AuthRedirectState).from
  if (!from) {
    return fallback
  }

  let candidate: string
  let pathname: string

  if (typeof from === 'string') {
    const trimmed = from.trim()
    if (!isSafeRelativePath(trimmed)) {
      return fallback
    }
    pathname = trimmed.split(/[?#]/, 1)[0] ?? ''
    candidate = trimmed
  } else if (typeof from === 'object' && typeof from.pathname === 'string') {
    pathname = from.pathname.trim()
    if (!isSafeRelativePath(pathname)) {
      return fallback
    }
    const search = typeof from.search === 'string' ? from.search : ''
    const hash = typeof from.hash === 'string' ? from.hash : ''
    candidate = `${pathname}${search}${hash}`
  } else {
    return fallback
  }

  if (isAuthRoute(pathname)) {
    return fallback
  }

  return candidate
}
