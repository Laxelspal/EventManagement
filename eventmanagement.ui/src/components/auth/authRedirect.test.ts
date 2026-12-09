import { describe, expect, it } from 'vitest'
import { resolvePostAuthRedirect } from './authRedirect'

describe('resolvePostAuthRedirect', () => {
  it('returns fallback when state is missing or invalid', () => {
    expect(resolvePostAuthRedirect(null)).toBe('/events')
    expect(resolvePostAuthRedirect(undefined)).toBe('/events')
    expect(resolvePostAuthRedirect({})).toBe('/events')
    expect(resolvePostAuthRedirect({ from: null })).toBe('/events')
    expect(resolvePostAuthRedirect('not-an-object')).toBe('/events')
  })

  it('reconstructs pathname, search, and hash from a React Router Location', () => {
    expect(
      resolvePostAuthRedirect({
        from: {
          pathname: '/my-registrations',
          search: '?tab=upcoming',
          hash: '#tickets',
        },
      }),
    ).toBe('/my-registrations?tab=upcoming#tickets')
  })

  it('accepts safe relative string paths', () => {
    expect(resolvePostAuthRedirect({ from: '/profile?section=contact' })).toBe(
      '/profile?section=contact',
    )
  })

  it('blocks open redirects and protocol-relative URLs', () => {
    expect(resolvePostAuthRedirect({ from: 'https://evil.example/phish' })).toBe(
      '/events',
    )
    expect(resolvePostAuthRedirect({ from: '//evil.example/phish' })).toBe(
      '/events',
    )
    expect(
      resolvePostAuthRedirect({
        from: { pathname: '//evil.example', search: '', hash: '' },
      }),
    ).toBe('/events')
  })

  it('prevents redirect loops back to /login or /register', () => {
    expect(resolvePostAuthRedirect({ from: '/login' })).toBe('/events')
    expect(resolvePostAuthRedirect({ from: '/register?ref=1' })).toBe('/events')
    expect(
      resolvePostAuthRedirect({
        from: { pathname: '/login', search: '?next=/profile', hash: '' },
      }),
    ).toBe('/events')
  })
})
