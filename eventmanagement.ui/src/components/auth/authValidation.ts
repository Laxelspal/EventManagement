const EMAIL_REGEX = /^[^\s@]+@[^\s@]+\.[^\s@]+$/

export function validateEmail(rawEmail: string): string | undefined {
  const email = rawEmail.trim()
  if (!email) {
    return 'Email is required.'
  }
  if (email.length > 256) {
    return 'Email must be 256 characters or fewer.'
  }
  if (!EMAIL_REGEX.test(email)) {
    return 'Please enter a valid email address.'
  }
  return undefined
}
