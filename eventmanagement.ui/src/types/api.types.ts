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
export type UserSummary = Schemas['UserSummaryDto']
export type UserRole = Schemas['UserRole']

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

// Categories
export type Category = Schemas['CategoryDto']
export type CreateCategoryRequest = Schemas['CreateCategoryRequest']
export type UpdateCategoryRequest = Schemas['UpdateCategoryRequest']

// Events (including pagination, search & sort query params directly from OpenAPI)
export type EventListItem = Schemas['EventListItemDto']
export type EventDetails = Schemas['EventDetailsDto']
export type CreateEventRequest = Schemas['CreateEventRequest']
export type UpdateEventRequest = Schemas['UpdateEventRequest']
export type EventStatus = Schemas['EventStatus']
export type PagedEventList = Schemas['PagedResultDtoOfEventListItemDto']
export type EventQueryParams = NonNullable<
  paths['/api/Events']['get']['parameters']['query']
>
