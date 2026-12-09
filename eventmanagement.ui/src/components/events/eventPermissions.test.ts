import { describe, expect, it } from 'vitest'
import {
  EventStatusValues,
  UserRoleValues,
  type UserSummary,
} from '../../types/api.types'
import {
  canCancelEvent,
  canChangeEventStatus,
  canCheckInEventAttendees,
  canCreateEvent,
  canDeleteEvent,
  canEditEvent,
  canManageEvent,
  canViewEventAttendees,
  getAvailableStatusTransitions,
} from './eventPermissions'

const ORGANIZER_A_ID = '11111111-1111-1111-1111-111111111111'
const ORGANIZER_B_ID = '22222222-2222-2222-2222-222222222222'

const attendee: UserSummary = {
  id: '33333333-3333-3333-3333-333333333333',
  fullName: 'Attendee User',
  email: 'attendee@test.local',
  role: UserRoleValues.Attendee,
  isActive: true,
}

const organizerA: UserSummary = {
  id: ORGANIZER_A_ID,
  fullName: 'Organizer A',
  email: 'org-a@test.local',
  role: UserRoleValues.Organizer,
  isActive: true,
}

const admin: UserSummary = {
  id: '44444444-4444-4444-4444-444444444444',
  fullName: 'Admin User',
  email: 'admin@test.local',
  role: UserRoleValues.Admin,
  isActive: true,
}

describe('eventPermissions', () => {
  it('allows creating events only for active Organizers and Admins', () => {
    expect(canCreateEvent(null)).toBe(false)
    expect(canCreateEvent(attendee)).toBe(false)
    expect(canCreateEvent({ ...organizerA, isActive: false })).toBe(false)
    expect(canCreateEvent(organizerA)).toBe(true)
    expect(canCreateEvent(admin)).toBe(true)
  })

  it('allows Organizers to manage only their own events (case-insensitive GUID) and Admins to manage all', () => {
    expect(canManageEvent(null, ORGANIZER_A_ID)).toBe(false)
    expect(canManageEvent(attendee, ORGANIZER_A_ID)).toBe(false)
    expect(canManageEvent(organizerA, ORGANIZER_A_ID.toUpperCase())).toBe(true)
    expect(canManageEvent(organizerA, ORGANIZER_B_ID)).toBe(false)
    expect(canManageEvent(admin, ORGANIZER_B_ID)).toBe(true)
  })

  it('hides Edit for Cancelled or Completed events while still allowing Delete for authorized managers', () => {
    const cancelledEvent = {
      id: '99999999-9999-9999-9999-999999999999',
      organizerId: ORGANIZER_A_ID,
      status: EventStatusValues.Cancelled,
    }
    const completedEvent = {
      ...cancelledEvent,
      status: EventStatusValues.Completed,
    }
    const publishedEvent = {
      ...cancelledEvent,
      status: EventStatusValues.Published,
    }

    expect(canEditEvent(organizerA, publishedEvent)).toBe(true)
    expect(canEditEvent(organizerA, cancelledEvent)).toBe(false)
    expect(canEditEvent(organizerA, completedEvent)).toBe(false)
    expect(canEditEvent(admin, cancelledEvent)).toBe(false)

    expect(canDeleteEvent(organizerA, cancelledEvent)).toBe(true)
    expect(canDeleteEvent(admin, completedEvent)).toBe(true)
    expect(canDeleteEvent(attendee, publishedEvent)).toBe(false)
  })

  it('controls Change Status and Cancel Event by role, ownership, and current status', () => {
    const draftEvent = {
      id: '99999999-9999-9999-9999-999999999999',
      organizerId: ORGANIZER_A_ID,
      status: EventStatusValues.Draft,
    }
    const publishedEvent = { ...draftEvent, status: EventStatusValues.Published }
    const cancelledEvent = { ...draftEvent, status: EventStatusValues.Cancelled }
    const completedEvent = { ...draftEvent, status: EventStatusValues.Completed }
    const otherOrgEvent = { ...publishedEvent, organizerId: ORGANIZER_B_ID }

    expect(getAvailableStatusTransitions(EventStatusValues.Draft)).toEqual([
      EventStatusValues.Published,
    ])
    expect(getAvailableStatusTransitions(EventStatusValues.Published)).toEqual([
      EventStatusValues.Draft,
      EventStatusValues.Completed,
    ])
    expect(getAvailableStatusTransitions(EventStatusValues.Cancelled)).toEqual([])
    expect(getAvailableStatusTransitions(EventStatusValues.Completed)).toEqual([])

    expect(canChangeEventStatus(organizerA, draftEvent)).toBe(true)
    expect(canChangeEventStatus(organizerA, publishedEvent)).toBe(true)
    expect(canChangeEventStatus(organizerA, cancelledEvent)).toBe(false)
    expect(canChangeEventStatus(organizerA, completedEvent)).toBe(false)
    expect(canChangeEventStatus(organizerA, otherOrgEvent)).toBe(false)
    expect(canChangeEventStatus(admin, otherOrgEvent)).toBe(true)
    expect(canChangeEventStatus(attendee, publishedEvent)).toBe(false)

    expect(canCancelEvent(organizerA, draftEvent)).toBe(true)
    expect(canCancelEvent(organizerA, publishedEvent)).toBe(true)
    expect(canCancelEvent(organizerA, cancelledEvent)).toBe(false)
    expect(canCancelEvent(organizerA, completedEvent)).toBe(false)
    expect(canCancelEvent(organizerA, otherOrgEvent)).toBe(false)
    expect(canCancelEvent(admin, otherOrgEvent)).toBe(true)
    expect(canCancelEvent(attendee, publishedEvent)).toBe(false)
  })

  it('controls viewing attendees and checking in by role, ownership, and event status', () => {
    const publishedEvent = {
      id: '99999999-9999-9999-9999-999999999999',
      organizerId: ORGANIZER_A_ID,
      status: EventStatusValues.Published,
    }
    const cancelledEvent = {
      ...publishedEvent,
      status: EventStatusValues.Cancelled,
    }
    const completedEvent = {
      ...publishedEvent,
      status: EventStatusValues.Completed,
    }
    const otherOrgEvent = { ...publishedEvent, organizerId: ORGANIZER_B_ID }

    expect(canViewEventAttendees(null, publishedEvent)).toBe(false)
    expect(canViewEventAttendees(attendee, publishedEvent)).toBe(false)
    expect(canViewEventAttendees(organizerA, otherOrgEvent)).toBe(false)
    expect(canViewEventAttendees(organizerA, publishedEvent)).toBe(true)
    expect(canViewEventAttendees(organizerA, cancelledEvent)).toBe(true)
    expect(canViewEventAttendees(organizerA, completedEvent)).toBe(true)
    expect(canViewEventAttendees(admin, otherOrgEvent)).toBe(true)

    expect(canCheckInEventAttendees(attendee, publishedEvent)).toBe(false)
    expect(canCheckInEventAttendees(organizerA, otherOrgEvent)).toBe(false)
    expect(canCheckInEventAttendees(organizerA, publishedEvent)).toBe(true)
    expect(canCheckInEventAttendees(organizerA, completedEvent)).toBe(true)
    expect(canCheckInEventAttendees(organizerA, cancelledEvent)).toBe(false)
    expect(canCheckInEventAttendees(admin, cancelledEvent)).toBe(false)
    expect(canCheckInEventAttendees(admin, otherOrgEvent)).toBe(true)
  })
})
