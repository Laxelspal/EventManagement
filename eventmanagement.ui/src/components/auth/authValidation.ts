const EMAIL_REGEX = /^[^\s@]+@[^\s@]+\.[^\s@]+$/
const PHONE_ALLOWED_REGEX = /^[+\d\s().-]+$/

export function validateFullName(rawFullName: string): string | undefined {
  const fullName = rawFullName.trim()
  if (!fullName) {
    return 'Full name is required.'
  }
  if (fullName.length < 2) {
    return 'Full name must be at least 2 characters.'
  }
  if (fullName.length > 150) {
    return 'Full name must be 150 characters or fewer.'
  }
  return undefined
}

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

export function validatePhoneNumber(rawPhoneNumber: string): string | undefined {
  const phone = rawPhoneNumber.trim()
  if (!phone) {
    return undefined
  }
  const digitCount = phone.replace(/\D/g, '').length
  if (phone.length > 30) {
    return 'Phone number must be 30 characters or fewer.'
  }
  if (!PHONE_ALLOWED_REGEX.test(phone) || digitCount < 7) {
    return 'Please enter a valid phone number.'
  }
  return undefined
}
