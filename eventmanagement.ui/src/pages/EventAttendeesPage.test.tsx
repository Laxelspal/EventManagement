import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AuthContext, type AuthContextValue } from '../context/authContext'
import { ToastContext, type ToastContextValue } from '../context/toastContext'
import { ApiError } from '../services/api/apiClient'
import { attendanceService } from '../services/attendance.service'
import { eventsService } from '../services/events.service'
import { registrationsService } from '../services/registrations.service'
import {
  AttendanceStatusValues,
  EventStatusValues,
  RegistrationStatusValues,
  UserRoleValues,
  type AttendanceItem,
  type EventDetails,
  type RegistrationItem,
  type UserRole,
} from '../types/api.types'
import { EventAttendeesPage } from './EventAttendeesPage'

vi.mock('../services/events.service', () => ({
  eventsService: {
    getById: vi.fn(),
  },
}))

vi.mock('../services/registrations.service', () => ({
  registrationsService: {
    getEventRegistrations: vi.fn(),
  },
}))

vi.mock('../services/attendance.service', () => ({
  attendanceService: {
    checkIn: vi.fn(),
    checkOut: vi.fn(),
    getEventAttendance: vi.fn(),
  },
}))

const EVENT_ID = '11111111-2222-3333-4444-555555555555'
const ORGANIZER_ID = '33333333-3333-3333-3333-333333333333'
const OTHER_ORGANIZER_ID = '44444444-4444-4444-4444-444444444444'
const ADMIN_ID = '55555555-5555-5555-5555-555555555555'

function buildEvent(overrides: Partial<EventDetails> = {}): EventDetails {
  return {
    id: EVENT_ID,
    title: 'React Architecture Summit',
    slug: 'react-architecture-summit',
    description: 'Deep dive into Clean Architecture and React.',
    venueName: 'Tech Hub',
    city: 'Seattle',
    isOnline: false,
    startAtUtc: '2026-12-20T10:00:00Z',
    endAtUtc: '2026-12-20T16:00:00Z',
    capacity: 50,
    registeredCount: 2,
    remainingCapacity: 48,
    ticketPrice: 25,
    currency: 'USD',
    status: EventStatusValues.Published,
    organizer: {
      id: ORGANIZER_ID,
      fullName: 'Lead Organizer',
      email: 'org@test.local',
    },
    ...overrides,
  }
}

function buildRegistration(
  overrides: Partial<RegistrationItem> = {},
): RegistrationItem {
  return {
    id: 'reg-1',
    eventId: EVENT_ID,
    eventTitle: 'React Architecture Summit',
    eventSlug: 'react-architecture-summit',
    eventStartAtUtc: '2026-12-20T10:00:00Z',
    eventEndAtUtc: '2026-12-20T16:00:00Z',
    venueName: 'Tech Hub',
    city: 'Seattle',
    isOnline: false,
    eventStatus: EventStatusValues.Published,
    currency: 'USD',
    userId: 'user-1',
    attendeeFullName: 'Alice Johnson',
    attendeeEmail: 'alice@test.local',
    ticketCode: 'TKT-20261209-ALICE001',
    unitPrice: 25,
    status: RegistrationStatusValues.Confirmed,
    registeredAtUtc: '2026-12-08T10:00:00Z',
    ...overrides,
  }
}

function buildAttendance(
  overrides: Partial<AttendanceItem> = {},
): AttendanceItem {
  return {
    id: 'att-1',
    registrationId: 'reg-1',
    eventId: EVENT_ID,
    eventTitle: 'React Architecture Summit',
    userId: 'user-1',
    attendeeFullName: 'Alice Johnson',
    attendeeEmail: 'alice@test.local',
    ticketCode: 'TKT-20261209-ALICE001',
    registrationStatus: RegistrationStatusValues.Confirmed,
    status: AttendanceStatusValues.CheckedIn,
    checkedInAtUtc: '2026-12-09T11:30:00Z',
    checkedOutAtUtc: null,
    checkedInByUserId: ORGANIZER_ID,
    checkedInByName: 'Lead Organizer',
    notes: null,
    ...overrides,
  }
}

function renderPage(options?: {
  role?: UserRole
  userId?: string
  showToast?: ToastContextValue['showToast']
}) {
  const role = options?.role ?? UserRoleValues.Organizer
  const userId = options?.userId ?? ORGANIZER_ID
  const showToast: ToastContextValue['showToast'] =
    options?.showToast ?? vi.fn()

  const authValue: AuthContextValue = {
    user: {
      id: userId,
      fullName: role === UserRoleValues.Admin ? 'Admin User' : 'Lead Organizer',
      email: 'manager@test.local',
      role,
      isActive: true,
    },
    isAuthenticated: true,
    isInitializing: false,
    login: vi.fn(),
    register: vi.fn(),
    logout: vi.fn(),
    refreshUser: vi.fn(),
    hasRole: (...roles) => roles.includes(role),
  }

  const toastValue: ToastContextValue = {
    showToast,
    dismissToast: vi.fn(),
  }

  return render(
    <AuthContext.Provider value={authValue}>
      <ToastContext.Provider value={toastValue}>
        <MemoryRouter initialEntries={[`/events/${EVENT_ID}/attendees`]}>
          <Routes>
            <Route
              path="/events/:id/attendees"
              element={<EventAttendeesPage />}
            />
            <Route path="/events/:id" element={<div>Event Details Page</div>} />
          </Routes>
        </MemoryRouter>
      </ToastContext.Provider>
    </AuthContext.Provider>,
  )
}

describe('EventAttendeesPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('checks in a confirmed registrant and supports checking out from the Registrants tab', async () => {
    const user = userEvent.setup()
    const showToast = vi.fn()

    const reg1 = buildRegistration()
    const reg2 = buildRegistration({
      id: 'reg-2',
      userId: 'user-2',
      attendeeFullName: 'Bob Smith',
      attendeeEmail: 'bob@test.local',
      ticketCode: 'TKT-20261209-BOB00002',
      status: RegistrationStatusValues.Pending,
    })
    const checkedInAlice = buildAttendance()
    const checkedOutAlice = buildAttendance({
      status: AttendanceStatusValues.CheckedOut,
      checkedOutAtUtc: '2026-12-09T14:00:00Z',
    })

    vi.mocked(eventsService.getById).mockResolvedValue(buildEvent())
    vi.mocked(registrationsService.getEventRegistrations).mockResolvedValue({
      totalCount: 2,
      items: [reg1, reg2],
    })
    vi.mocked(attendanceService.getEventAttendance)
      .mockResolvedValueOnce({ totalCount: 0, items: [] })
      .mockResolvedValueOnce({ totalCount: 1, items: [checkedInAlice] })
      .mockResolvedValue({ totalCount: 1, items: [checkedOutAlice] })
    vi.mocked(attendanceService.checkIn).mockResolvedValue(checkedInAlice)
    vi.mocked(attendanceService.checkOut).mockResolvedValue(checkedOutAlice)

    renderPage({ role: UserRoleValues.Admin, userId: ADMIN_ID, showToast })

    expect(
      await screen.findByRole('heading', { name: 'Attendees & Check-In' }),
    ).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Back' })).toHaveAttribute(
      'href',
      `/events/${EVENT_ID}`,
    )
    expect(await screen.findByText('Alice Johnson')).toBeInTheDocument()
    expect(screen.getByText('Bob Smith')).toBeInTheDocument()

    // Check In Alice
    await user.click(screen.getByRole('button', { name: /Check In/i }))

    await waitFor(() => {
      expect(attendanceService.checkIn).toHaveBeenCalledWith({
        eventId: EVENT_ID,
        registrationId: 'reg-1',
      })
    })
    expect(showToast).toHaveBeenCalledWith(
      'Checked in Alice Johnson (TKT-20261209-ALICE001).',
      'success',
    )

    // Check Out button now appears next to Checked In badge
    const checkOutBtn = await screen.findByRole('button', {
      name: /Check Out/i,
    })
    await user.click(checkOutBtn)

    await waitFor(() => {
      expect(attendanceService.checkOut).toHaveBeenCalledWith({
        eventId: EVENT_ID,
        registrationId: 'reg-1',
      })
    })
    expect(showToast).toHaveBeenCalledWith(
      'Checked out Alice Johnson (TKT-20261209-ALICE001).',
      'info',
    )
    expect(
      await within(screen.getByRole('table')).findByText('Checked Out'),
    ).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: /Check Out/i }),
    ).not.toBeInTheDocument()
  })

  it('supports checking out an attendee directly from the Attendance Log tab', async () => {
    const user = userEvent.setup()
    const showToast = vi.fn()

    const checkedInAlice = buildAttendance()
    const checkedOutAlice = buildAttendance({
      status: AttendanceStatusValues.CheckedOut,
      checkedOutAtUtc: '2026-12-09T15:15:00Z',
    })

    vi.mocked(eventsService.getById).mockResolvedValue(buildEvent())
    vi.mocked(registrationsService.getEventRegistrations).mockResolvedValue({
      totalCount: 1,
      items: [buildRegistration()],
    })
    vi.mocked(attendanceService.getEventAttendance)
      .mockResolvedValueOnce({ totalCount: 1, items: [checkedInAlice] })
      .mockResolvedValueOnce({ totalCount: 1, items: [checkedInAlice] })
      .mockResolvedValue({ totalCount: 1, items: [checkedOutAlice] })
    vi.mocked(attendanceService.checkOut).mockResolvedValue(checkedOutAlice)

    renderPage({ showToast })

    expect(await screen.findByText('Alice Johnson')).toBeInTheDocument()

    // Switch to Attendance Log tab
    await user.click(screen.getByRole('tab', { name: /Attendance Log/i }))

    expect(await screen.findByText('Lead Organizer')).toBeInTheDocument()

    await user.click(await screen.findByRole('button', { name: /Check Out/i }))

    await waitFor(() => {
      expect(attendanceService.checkOut).toHaveBeenCalledWith({
        eventId: EVENT_ID,
        registrationId: 'reg-1',
      })
    })
    expect(showToast).toHaveBeenCalledWith(
      'Checked out Alice Johnson (TKT-20261209-ALICE001).',
      'info',
    )
    expect(
      await within(screen.getByRole('table')).findByText('Checked Out'),
    ).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: /Check Out/i }),
    ).not.toBeInTheDocument()
  })

  it('displays backend conflict error when row check-in fails with 409', async () => {
    const user = userEvent.setup()

    vi.mocked(eventsService.getById).mockResolvedValue(buildEvent())
    vi.mocked(registrationsService.getEventRegistrations).mockResolvedValue({
      totalCount: 1,
      items: [buildRegistration()],
    })
    vi.mocked(attendanceService.getEventAttendance).mockResolvedValue({
      totalCount: 0,
      items: [],
    })
    vi.mocked(attendanceService.checkIn).mockRejectedValue(
      new ApiError('This registration has already been checked in.', {
        statusCode: 409,
      }),
    )

    renderPage()

    expect(await screen.findByText('Alice Johnson')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: /Check In/i }))

    expect(
      await screen.findByText('This registration has already been checked in.'),
    ).toBeInTheDocument()
  })

  it('disables check-in and check-out for cancelled events while still displaying registrants', async () => {
    vi.mocked(eventsService.getById).mockResolvedValue(
      buildEvent({ status: EventStatusValues.Cancelled }),
    )
    vi.mocked(registrationsService.getEventRegistrations).mockResolvedValue({
      totalCount: 1,
      items: [buildRegistration()],
    })
    vi.mocked(attendanceService.getEventAttendance).mockResolvedValue({
      totalCount: 0,
      items: [],
    })

    renderPage()

    expect(
      await screen.findByText(
        /Check-in and check-out are disabled because this event has been cancelled/i,
      ),
    ).toBeInTheDocument()
    expect(await screen.findByText('Alice Johnson')).toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: /Check In/i }),
    ).not.toBeInTheDocument()
  })

  it('shows Access Denied when a non-owning Organizer opens another organizer event', async () => {
    vi.mocked(eventsService.getById).mockResolvedValue(buildEvent())

    renderPage({
      role: UserRoleValues.Organizer,
      userId: OTHER_ORGANIZER_ID,
    })

    expect(await screen.findByText('Access Denied')).toBeInTheDocument()
    expect(registrationsService.getEventRegistrations).not.toHaveBeenCalled()
    expect(attendanceService.getEventAttendance).not.toHaveBeenCalled()
  })
})
