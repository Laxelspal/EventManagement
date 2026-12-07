const rawApiBaseUrl = import.meta.env.VITE_API_BASE_URL?.trim()

if (!rawApiBaseUrl) {
  throw new Error(
    'Missing VITE_API_BASE_URL environment variable. Define it in .env.development or .env.local.',
  )
}

export const env = {
  apiBaseUrl: rawApiBaseUrl.replace(/\/+$/, ''),
} as const
