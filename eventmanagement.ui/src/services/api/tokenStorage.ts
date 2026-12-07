const ACCESS_TOKEN_KEY = 'event_management_access_token'
const EXPIRES_AT_KEY = 'event_management_token_expires_at'

type UnauthorizedListener = () => void
const listeners = new Set<UnauthorizedListener>()

export const tokenStorage = {
  getToken(): string | null {
    const token = localStorage.getItem(ACCESS_TOKEN_KEY)
    if (!token) return null

    const expiresAt = localStorage.getItem(EXPIRES_AT_KEY)
    if (expiresAt && Date.now() >= Date.parse(expiresAt)) {
      this.clear()
      return null
    }

    return token
  },

  setToken(accessToken: string, expiresAtUtc?: string): void {
    localStorage.setItem(ACCESS_TOKEN_KEY, accessToken)
    if (expiresAtUtc) {
      localStorage.setItem(EXPIRES_AT_KEY, expiresAtUtc)
    } else {
      localStorage.removeItem(EXPIRES_AT_KEY)
    }
  },

  clear(): void {
    localStorage.removeItem(ACCESS_TOKEN_KEY)
    localStorage.removeItem(EXPIRES_AT_KEY)
  },

  onUnauthorized(listener: UnauthorizedListener): () => void {
    listeners.add(listener)
    return () => listeners.delete(listener)
  },

  notifyUnauthorized(): void {
    this.clear()
    listeners.forEach((listener) => listener())
  },
}
