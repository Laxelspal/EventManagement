import type { components, paths } from './api.generated'

type Schemas = components['schemas']

// Common response envelope
export interface ApiResponse<T> {
  success: boolean
  data: T | null
  error: string | null
}

// Auth & Users
export type LoginRequest = Schemas['LoginRequest']
export type RegisterRequest = Schemas['RegisterRequest']
export type AuthResponse = Schemas['AuthResponse']
export type UserSummary = Schemas['UserSummaryDto'] & {
  profileImageUrl?: string | null
}
export type UserRole = Schemas['UserRole']

export interface UserDetails extends UserSummary {
  lastModifiedAt?: string | null
  organizedEventsCount?: number
  registrationsCount?: number
}

export interface UpdateUserProfileRequest {
  fullName: string
  phoneNumber?: string | null
  role?: UserRole | null
}

export interface UpdateUserStatusRequest {
  isActive: boolean
}

export interface PagedUserList {
  totalCount?: number | string
  items?: UserSummary[]
}

export interface UserQueryParams {
  Search?: string
  SortBy?: string
  IsDescending?: boolean
  Skip?: number | string
  Take?: number | string
  Role?: UserRole
  IsActive?: boolean
}

export const UserRoleValues = {
  Attendee: 1,
  Organizer: 2,
  Admin: 3,
} as const satisfies Record<string, UserRole>

export const EventStatusValues = {
  Draft: 1,
  Published: 2,
  Cancelled: 3,
  Completed: 4,
} as const satisfies Record<string, Schemas['EventStatus']>

export const RegistrationStatusValues = {
  Pending: 1,
  Confirmed: 2,
  Cancelled: 3,
  Waitlisted: 4,
} as const

export type RegistrationStatus =
  (typeof RegistrationStatusValues)[keyof typeof RegistrationStatusValues]

export const PaymentMethodValues = {
  Card: 1,
  BankTransfer: 2,
  Cash: 3,
  Free: 4,
} as const

export type PaymentMethod =
  (typeof PaymentMethodValues)[keyof typeof PaymentMethodValues]

export const PaymentStatusValues = {
  Pending: 1,
  Succeeded: 2,
  Failed: 3,
  Refunded: 4,
} as const

export type PaymentStatus =
  (typeof PaymentStatusValues)[keyof typeof PaymentStatusValues]

export const SimulatedPaymentOutcomeValues = {
  Auto: 0,
  Succeed: 1,
  Fail: 2,
} as const

export type SimulatedPaymentOutcome =
  (typeof SimulatedPaymentOutcomeValues)[keyof typeof SimulatedPaymentOutcomeValues]

export const AttendanceStatusValues = {
  CheckedIn: 1,
  CheckedOut: 2,
} as const

export type AttendanceStatus =
  (typeof AttendanceStatusValues)[keyof typeof AttendanceStatusValues]

// Categories
export type Category = Schemas['CategoryDto']
export type CreateCategoryRequest = Schemas['CreateCategoryRequest']
export type UpdateCategoryRequest = Schemas['UpdateCategoryRequest']

// Events (including pagination, search & sort query params directly from OpenAPI)
export type EventListItem = Schemas['EventListItemDto'] & {
  imageUrl?: string | null
}

export interface CurrentUserEventRegistration {
  id: string
  ticketCode: string
  unitPrice: number
  status: RegistrationStatus
  registeredAtUtc: string
}

export type EventDetails = Schemas['EventDetailsDto'] & {
  imageUrl?: string | null
  registeredCount?: number
  remainingCapacity?: number
  isCurrentUserRegistered?: boolean
  currentUserRegistration?: CurrentUserEventRegistration | null
}

export type CreateEventRequest = Schemas['CreateEventRequest']
export type UpdateEventRequest = Schemas['UpdateEventRequest']
export type EventStatus = Schemas['EventStatus']
export interface UpdateEventStatusRequest {
  status: EventStatus
}
export type PagedEventList = Schemas['PagedResultDtoOfEventListItemDto']
export type EventQueryParams = NonNullable<
  paths['/api/Events']['get']['parameters']['query']
>

// Registrations
export interface RegistrationItem {
  id: string
  eventId: string
  eventTitle: string
  eventSlug: string
  eventStartAtUtc: string
  eventEndAtUtc: string
  venueName: string
  city?: string | null
  isOnline: boolean
  eventStatus: EventStatus
  currency: string
  userId: string
  attendeeFullName: string
  attendeeEmail: string
  ticketCode: string
  unitPrice: number
  status: RegistrationStatus
  registeredAtUtc: string
  cancelledAtUtc?: string | null
  cancellationReason?: string | null
}

export interface CreateRegistrationRequest {
  eventId: string
}

export interface CancelRegistrationRequest {
  reason?: string | null
}

export interface PagedRegistrationList {
  totalCount?: number | string
  items?: RegistrationItem[]
}

export interface RegistrationQueryParams {
  Search?: string
  SortBy?: string
  IsDescending?: boolean
  Skip?: number | string
  Take?: number | string
  Status?: RegistrationStatus
  EventId?: string
  FromDateUtc?: string
  ToDateUtc?: string
}

// Payments
export interface PaymentItem {
  id: string
  registrationId: string
  ticketCode: string
  eventId: string
  eventTitle: string
  userId: string
  attendeeFullName: string
  attendeeEmail: string
  amount: number
  currency: string
  status: PaymentStatus
  method: PaymentMethod
  provider?: string | null
  transactionReference?: string | null
  paidAtUtc?: string | null
  failureReason?: string | null
  refundedAtUtc?: string | null
  refundReason?: string | null
  createdAt: string
  registrationStatus: RegistrationStatus
}

export interface SimulatePaymentRequest {
  registrationId: string
  method?: PaymentMethod | null
  outcome?: SimulatedPaymentOutcome
  failureReason?: string | null
  idempotencyKey?: string | null
}

export interface PagedPaymentList {
  totalCount?: number | string
  items?: PaymentItem[]
}

export interface PaymentQueryParams {
  Search?: string
  SortBy?: string
  IsDescending?: boolean
  Skip?: number | string
  Take?: number | string
  RegistrationId?: string
  EventId?: string
  Status?: PaymentStatus
  Method?: PaymentMethod
  FromDateUtc?: string
  ToDateUtc?: string
}

// Attendance
export interface AttendanceItem {
  id: string
  registrationId: string
  eventId: string
  eventTitle: string
  userId: string
  attendeeFullName: string
  attendeeEmail: string
  ticketCode: string
  registrationStatus: RegistrationStatus
  status: AttendanceStatus
  checkedInAtUtc: string
  checkedOutAtUtc?: string | null
  checkedInByUserId?: string | null
  checkedInByName?: string | null
  notes?: string | null
}

export interface CheckInAttendanceRequest {
  eventId: string
  registrationId?: string | null
  ticketCode?: string | null
  notes?: string | null
}

export interface CheckOutAttendanceRequest {
  eventId: string
  registrationId?: string | null
  ticketCode?: string | null
  notes?: string | null
}

export interface PagedAttendanceList {
  totalCount?: number | string
  items?: AttendanceItem[]
}

export interface AttendanceQueryParams {
  Search?: string
  SortBy?: string
  IsDescending?: boolean
  Skip?: number | string
  Take?: number | string
  Status?: AttendanceStatus
}
