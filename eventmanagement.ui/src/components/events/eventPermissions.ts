import {
  EventStatusValues,
  UserRoleValues,
  type EventListItem,
  type EventStatus,
  type UserSummary,
} from '../../types/api.types'

type ManageableEvent = Pick<EventListItem, 'id' | 'organizerId' | 'status'>

export function canCreateEvent(user: UserSummary | null | undefined): boolean {
  if (!user || user.isActive === false) return false
  return (
    user.role === UserRoleValues.Organizer || user.role === UserRoleValues.Admin
  )
}

export function canManageEvent(
  user: UserSummary | null | undefined,
  organizerId?: string | null,
): boolean {
  if (!user?.id || user.isActive === false) return false

  if (user.role === UserRoleValues.Admin) {
    return true
  }

  if (user.role === UserRoleValues.Organizer) {
    return Boolean(
      organizerId &&
        organizerId.trim().toLowerCase() === user.id.trim().toLowerCase(),
    )
  }

  return false
}

export function canEditEvent(
  user: UserSummary | null | undefined,
  event: ManageableEvent,
): boolean {
  if (!event.id || !canManageEvent(user, event.organizerId)) {
    return false
  }

  return (
    event.status !== EventStatusValues.Cancelled &&
    event.status !== EventStatusValues.Completed
  )
}

export function getAvailableStatusTransitions(
  currentStatus?: EventStatus | null,
): EventStatus[] {
  switch (currentStatus) {
    case EventStatusValues.Draft:
      return [EventStatusValues.Published]
    case EventStatusValues.Published:
      return [EventStatusValues.Draft, EventStatusValues.Completed]
    default:
      return []
  }
}

export function canChangeEventStatus(
  user: UserSummary | null | undefined,
  event: ManageableEvent,
): boolean {
  if (!event.id || !canManageEvent(user, event.organizerId)) {
    return false
  }

  return getAvailableStatusTransitions(event.status).length > 0
}

export function canCancelEvent(
  user: UserSummary | null | undefined,
  event: ManageableEvent,
): boolean {
  if (!event.id || !canManageEvent(user, event.organizerId)) {
    return false
  }

  return (
    event.status !== EventStatusValues.Cancelled &&
    event.status !== EventStatusValues.Completed
  )
}

export function canDeleteEvent(
  user: UserSummary | null | undefined,
  event: Pick<EventListItem, 'id' | 'organizerId'>,
): boolean {
  return Boolean(event.id) && canManageEvent(user, event.organizerId)
}

export function canViewEventAttendees(
  user: UserSummary | null | undefined,
  event: Pick<EventListItem, 'id' | 'organizerId'>,
): boolean {
  return Boolean(event.id) && canManageEvent(user, event.organizerId)
}

export function canCheckInEventAttendees(
  user: UserSummary | null | undefined,
  event: ManageableEvent,
): boolean {
  if (!canViewEventAttendees(user, event)) {
    return false
  }

  return event.status !== EventStatusValues.Cancelled
}
