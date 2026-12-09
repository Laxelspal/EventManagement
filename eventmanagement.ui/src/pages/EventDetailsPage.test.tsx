import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AuthContext, type AuthContextValue } from '../context/authContext'
import { ToastContext, type ToastContextValue } from '../context/toastContext'
import { ApiError } from '../services/api/apiClient'
import { categoriesService } from '../services/categories.service'
import { eventsService } from '../services/events.service'
import { paymentsService } from '../services/payments.service'
import { registrationsService } from '../services/registrations.service'
import {
  EventStatusValues,
  PaymentMethodValues,
  PaymentStatusValues,
  RegistrationStatusValues,
  UserRoleValues,
  type EventDetails,
  type PaymentItem,
  type RegistrationItem,
  type UserRole,
} from '../types/api.types'
import { EventDetailsPage } from './EventDetailsPage'

vi.mock('../services/events.service', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../services/events.service')>()
  return {
    ...actual,
    eventsService: {
      getById: vi.fn(),
      create: vi.fn(),
      update: vi.fn(),
      updateStatus: vi.fn(),
      cancel: vi.fn(),
      remove: vi.fn(),
      uploadImage: vi.fn(),
      deleteImage: vi.fn(),
    },
  }
})

vi.mock('../services/categories.service', () => ({
  categoriesService: {
    getAll: vi.fn().mockResolvedValue([
      {
        id: '22222222-2222-2222-2222-222222222222',
        name: 'Engineering',
        slug: 'engineering',
        isActive: true,
      },
    ]),
  },
}))

vi.mock('../services/registrations.service', () => ({
  registrationsService: {
    create: vi.fn(),
    cancel: vi.fn(),
  },
}))

vi.mock('../services/payments.service', () => ({
  paymentsService: {
    simulate: vi.fn(),
  },
}))

const EVENT_ID = '11111111-2222-3333-4444-555555555555'
const USER_ID = 'aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee'
const ORGANIZER_ID = '33333333-3333-3333-3333-333333333333'
const OTHER_ORGANIZER_ID = '44444444-4444-4444-4444-444444444444'
const ADMIN_ID = '55555555-5555-5555-5555-555555555555'
const REG_ID = '99999999-8888-7777-6666-555555555555'

function buildEvent(overrides: Partial<EventDetails> = {}): EventDetails {
  const futureStart = new Date(Date.now() + 7 * 24 * 3600 * 1000).toISOString()
  const futureEnd = new Date(Date.now() + 7 * 24 * 3600 * 1000 + 3600 * 1000).toISOString()

  return {
    id: EVENT_ID,
    title: 'React Architecture Summit',
    slug: 'react-architecture-summit',
    description: 'Deep dive into Clean Architecture and React.',
    venueName: 'Tech Hub',
    city: 'Seattle',
    isOnline: false,
    startAtUtc: futureStart,
    endAtUtc: futureEnd,
    capacity: 50,
    registeredCount: 10,
    remainingCapacity: 40,
    isCurrentUserRegistered: false,
    currentUserRegistration: null,
    ticketPrice: 0,
    currency: 'USD',
    status: EventStatusValues.Published,
    category: {
      id: '22222222-2222-2222-2222-222222222222',
      name: 'Engineering',
      slug: 'engineering',
      isActive: true,
    },
    organizer: {
      id: '33333333-3333-3333-3333-333333333333',
      fullName: 'Alice Organizer',
      email: 'alice@eventms.local',
    },
    ...overrides,
  }
}

function buildRegistration(overrides: Partial<RegistrationItem> = {}): RegistrationItem {
  return {
    id: REG_ID,
    eventId: EVENT_ID,
    eventTitle: 'React Architecture Summit',
    eventSlug: 'react-architecture-summit',
    eventStartAtUtc: new Date(Date.now() + 7 * 24 * 3600 * 1000).toISOString(),
    eventEndAtUtc: new Date(Date.now() + 7 * 24 * 3600 * 1000 + 3600 * 1000).toISOString(),
    venueName: 'Tech Hub',
    city: 'Seattle',
    isOnline: false,
    eventStatus: EventStatusValues.Published,
    currency: 'USD',
    userId: USER_ID,
    attendeeFullName: 'Bob Attendee',
    attendeeEmail: 'bob@eventms.local',
    ticketCode: 'TKT-20261208-ABCD1234',
    unitPrice: 0,
    status: RegistrationStatusValues.Confirmed,
    registeredAtUtc: new Date().toISOString(),
    ...overrides,
  }
}

function renderEventDetailsPage(options?: {
  authenticated?: boolean
  role?: UserRole
  userId?: string
  showToast?: ToastContextValue['showToast']
}) {
  const authenticated = options?.authenticated ?? true
  const role = options?.role ?? UserRoleValues.Attendee
  const userId = options?.userId ?? USER_ID
  const showToast = options?.showToast ?? vi.fn()

  const authValue: AuthContextValue = {
    user: authenticated
      ? {
          id: userId,
          fullName: 'Bob Attendee',
          email: 'bob@eventms.local',
          role,
          isActive: true,
        }
      : null,
    isAuthenticated: authenticated,
    isInitializing: false,
    login: vi.fn(),
    register: vi.fn(),
    logout: vi.fn(),
    refreshUser: vi.fn(),
    hasRole: (...roles) => Boolean(authenticated && roles.includes(role)),
  }

  const toastValue: ToastContextValue = {
    showToast,
    dismissToast: vi.fn(),
  }

  return render(
    <ToastContext.Provider value={toastValue}>
      <AuthContext.Provider value={authValue}>
        <MemoryRouter initialEntries={[`/events/${EVENT_ID}`]}>
          <Routes>
            <Route path="/events" element={<h1>Events List Page</h1>} />
            <Route path="/events/:id" element={<EventDetailsPage />} />
          </Routes>
        </MemoryRouter>
      </AuthContext.Provider>
    </ToastContext.Provider>,
  )
}

describe('EventDetailsPage registration flow', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('opens LoginModal instead of calling registrations API when unauthenticated user clicks Register', async () => {
    const user = userEvent.setup()
    vi.mocked(eventsService.getById).mockResolvedValue(buildEvent())

    renderEventDetailsPage({ authenticated: false })

    const registerBtn = await screen.findByRole('button', { name: 'Register' })
    await user.click(registerBtn)

    expect(registrationsService.create).not.toHaveBeenCalled()
    expect(await screen.findByRole('dialog', { name: 'Log In' })).toBeInTheDocument()
  })

  it('registers immediately as Confirmed for a free event and displays ticket code', async () => {
    const user = userEvent.setup()
    const showToast = vi.fn()

    vi.mocked(eventsService.getById)
      .mockResolvedValueOnce(buildEvent({ ticketPrice: 0 }))
      .mockResolvedValueOnce(
        buildEvent({
          ticketPrice: 0,
          registeredCount: 11,
          remainingCapacity: 39,
          isCurrentUserRegistered: true,
          currentUserRegistration: {
            id: REG_ID,
            ticketCode: 'TKT-20261208-FREE9999',
            unitPrice: 0,
            status: RegistrationStatusValues.Confirmed,
            registeredAtUtc: new Date().toISOString(),
          },
        }),
      )

    vi.mocked(registrationsService.create).mockResolvedValue(
      buildRegistration({
        ticketCode: 'TKT-20261208-FREE9999',
        unitPrice: 0,
        status: RegistrationStatusValues.Confirmed,
      }),
    )

    renderEventDetailsPage({ authenticated: true, showToast })

    const registerBtn = await screen.findByRole('button', { name: 'Register' })
    await user.click(registerBtn)

    expect(registrationsService.create).toHaveBeenCalledWith({ eventId: EVENT_ID })
    expect(
      await screen.findByText(/Ticket: TKT-20261208-FREE9999/i),
    ).toBeInTheDocument()
    expect(screen.getByText(/39 \/ 50/)).toBeInTheDocument()
    expect(showToast).toHaveBeenCalledWith(
      expect.stringContaining('TKT-20261208-FREE9999'),
      'success',
    )
  })

  it('opens PaymentModal for paid events, handles failed payment retry, and confirms on payment success', async () => {
    const user = userEvent.setup()
    const showToast = vi.fn()

    const pendingEvent = buildEvent({
      ticketPrice: 49.99,
      registeredCount: 11,
      remainingCapacity: 39,
      isCurrentUserRegistered: true,
      currentUserRegistration: {
        id: REG_ID,
        ticketCode: 'TKT-20261208-PAID1234',
        unitPrice: 49.99,
        status: RegistrationStatusValues.Pending,
        registeredAtUtc: new Date().toISOString(),
      },
    })

    const confirmedEvent = buildEvent({
      ticketPrice: 49.99,
      registeredCount: 11,
      remainingCapacity: 39,
      isCurrentUserRegistered: true,
      currentUserRegistration: {
        id: REG_ID,
        ticketCode: 'TKT-20261208-PAID1234',
        unitPrice: 49.99,
        status: RegistrationStatusValues.Confirmed,
        registeredAtUtc: new Date().toISOString(),
      },
    })

    vi.mocked(eventsService.getById)
      .mockResolvedValueOnce(buildEvent({ ticketPrice: 49.99 }))
      .mockResolvedValueOnce(pendingEvent)
      .mockResolvedValueOnce(pendingEvent)
      .mockResolvedValueOnce(confirmedEvent)

    vi.mocked(registrationsService.create).mockResolvedValue(
      buildRegistration({
        ticketCode: 'TKT-20261208-PAID1234',
        unitPrice: 49.99,
        status: RegistrationStatusValues.Pending,
      }),
    )

    const failedPayment: PaymentItem = {
      id: '44444444-4444-4444-4444-444444444444',
      registrationId: REG_ID,
      ticketCode: 'TKT-20261208-PAID1234',
      eventId: EVENT_ID,
      eventTitle: 'React Architecture Summit',
      userId: USER_ID,
      attendeeFullName: 'Bob Attendee',
      attendeeEmail: 'bob@eventms.local',
      amount: 49.99,
      currency: 'USD',
      status: PaymentStatusValues.Failed,
      method: PaymentMethodValues.Card,
      failureReason: 'Simulated card decline',
      createdAt: new Date().toISOString(),
      registrationStatus: RegistrationStatusValues.Pending,
    }

    const succeededPayment: PaymentItem = {
      ...failedPayment,
      id: '55555555-5555-5555-5555-555555555555',
      status: PaymentStatusValues.Succeeded,
      failureReason: null,
      paidAtUtc: new Date().toISOString(),
      registrationStatus: RegistrationStatusValues.Confirmed,
    }

    vi.mocked(paymentsService.simulate)
      .mockResolvedValueOnce(failedPayment)
      .mockResolvedValueOnce(succeededPayment)

    renderEventDetailsPage({ authenticated: true, showToast })

    const registerBtn = await screen.findByRole('button', { name: 'Register' })
    await user.click(registerBtn)

    // Payment modal opens automatically for paid event
    expect(
      await screen.findByRole('dialog', { name: 'Complete Event Payment' }),
    ).toBeInTheDocument()

    // First attempt fails -> shows warning & rotates button to Retry Payment
    await user.click(screen.getByRole('button', { name: 'Confirm Payment' }))
    expect(await screen.findByText('Simulated card decline')).toBeInTheDocument()

    // Second attempt succeeds -> closes modal and updates registration to Confirmed
    await user.click(screen.getByRole('button', { name: 'Retry Payment' }))

    await waitFor(() => {
      expect(
        screen.queryByRole('dialog', { name: 'Complete Event Payment' }),
      ).not.toBeInTheDocument()
    })
    expect(
      await screen.findByText(/You are already registered for this event/i),
    ).toBeInTheDocument()
    expect(paymentsService.simulate).toHaveBeenCalledTimes(2)
  })

  it('displays conflict error and refreshes event state when duplicate registration returns 409', async () => {
    const user = userEvent.setup()

    vi.mocked(eventsService.getById)
      .mockResolvedValueOnce(buildEvent())
      .mockResolvedValueOnce(
        buildEvent({
          isCurrentUserRegistered: true,
          currentUserRegistration: {
            id: REG_ID,
            ticketCode: 'TKT-20261208-EXISTING',
            unitPrice: 0,
            status: RegistrationStatusValues.Confirmed,
            registeredAtUtc: new Date().toISOString(),
          },
        }),
      )

    vi.mocked(registrationsService.create).mockRejectedValue(
      new ApiError('You already have an active registration for this event.', {
        statusCode: 409,
      }),
    )

    renderEventDetailsPage({ authenticated: true })

    await user.click(await screen.findByRole('button', { name: 'Register' }))

    expect(
      await screen.findByText('You already have an active registration for this event.'),
    ).toBeInTheDocument()
    expect(
      await screen.findByText(/Ticket: TKT-20261208-EXISTING/i),
    ).toBeInTheDocument()
    expect(eventsService.getById).toHaveBeenCalledTimes(2)
  })
})

describe('EventDetailsPage management actions', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    vi.mocked(categoriesService.getAll).mockResolvedValue([
      {
        id: '22222222-2222-2222-2222-222222222222',
        name: 'Engineering',
        slug: 'engineering',
        isActive: true,
      },
    ])
  })

  it('hides management actions for attendees and non-owning organizers', async () => {
    vi.mocked(eventsService.getById).mockResolvedValue(buildEvent())

    const attendeeView = renderEventDetailsPage({
      authenticated: true,
      role: UserRoleValues.Attendee,
      userId: USER_ID,
    })
    expect(await screen.findByText('React Architecture Summit')).toBeInTheDocument()
    expect(
      screen.queryByRole('group', { name: 'Event management actions' }),
    ).not.toBeInTheDocument()
    attendeeView.unmount()

    renderEventDetailsPage({
      authenticated: true,
      role: UserRoleValues.Organizer,
      userId: OTHER_ORGANIZER_ID,
    })
    expect(await screen.findByText('React Architecture Summit')).toBeInTheDocument()
    expect(
      screen.queryByRole('group', { name: 'Event management actions' }),
    ).not.toBeInTheDocument()
  })

  it('allows owning organizer to edit an event using AddEventModal and refreshes data', async () => {
    const user = userEvent.setup()
    const showToast = vi.fn()
    const initialEvent = buildEvent()
    const updatedEvent = buildEvent({ title: 'Updated React Summit' })

    vi.mocked(eventsService.getById)
      .mockResolvedValueOnce(initialEvent)
      .mockResolvedValueOnce(initialEvent)
      .mockResolvedValueOnce(updatedEvent)
    vi.mocked(eventsService.update).mockResolvedValue(updatedEvent)

    renderEventDetailsPage({
      authenticated: true,
      role: UserRoleValues.Organizer,
      userId: ORGANIZER_ID,
      showToast,
    })

    const editBtn = await screen.findByRole('button', { name: 'Edit' })
    await user.click(editBtn)

    const dialog = await screen.findByRole('dialog', { name: 'Edit Event' })
    const titleInput = await within(dialog).findByLabelText(/Event Title/i)
    await user.clear(titleInput)
    await user.type(titleInput, 'Updated React Summit')

    await user.click(within(dialog).getByRole('button', { name: 'Save Changes' }))

    await waitFor(() => {
      expect(eventsService.update).toHaveBeenCalledWith(
        EVENT_ID,
        expect.objectContaining({ title: 'Updated React Summit' }),
        expect.any(AbortSignal),
      )
    })
    expect(showToast).toHaveBeenCalledWith('Event updated successfully.', 'success')
    expect(await screen.findByText('Updated React Summit')).toBeInTheDocument()
  })

  it('allows admin to change event status via PATCH /api/events/{id}/status', async () => {
    const user = userEvent.setup()
    const showToast = vi.fn()
    const draftEvent = buildEvent({ status: EventStatusValues.Draft })
    const publishedEvent = buildEvent({ status: EventStatusValues.Published })

    vi.mocked(eventsService.getById)
      .mockResolvedValueOnce(draftEvent)
      .mockResolvedValueOnce(publishedEvent)
    vi.mocked(eventsService.updateStatus).mockResolvedValue(publishedEvent)

    renderEventDetailsPage({
      authenticated: true,
      role: UserRoleValues.Admin,
      userId: ADMIN_ID,
      showToast,
    })

    await user.click(await screen.findByRole('button', { name: 'Change Status' }))

    const dialog = await screen.findByRole('dialog', { name: 'Change Event Status' })
    await user.click(within(dialog).getByRole('button', { name: 'Update Status' }))

    await waitFor(() => {
      expect(eventsService.updateStatus).toHaveBeenCalledWith(
        EVENT_ID,
        { status: EventStatusValues.Published },
        expect.any(AbortSignal),
      )
    })
    expect(showToast).toHaveBeenCalledWith(
      'Event status changed to Published.',
      'success',
    )
    expect(await screen.findByText('Published')).toBeInTheDocument()
  })

  it('confirms and cancels an event via PATCH /api/events/{id}/cancel and refreshes data', async () => {
    const user = userEvent.setup()
    const showToast = vi.fn()
    const publishedEvent = buildEvent({ status: EventStatusValues.Published })
    const cancelledEvent = buildEvent({ status: EventStatusValues.Cancelled })

    vi.mocked(eventsService.getById)
      .mockResolvedValueOnce(publishedEvent)
      .mockResolvedValueOnce(cancelledEvent)
    vi.mocked(eventsService.cancel).mockResolvedValue(null)

    renderEventDetailsPage({
      authenticated: true,
      role: UserRoleValues.Organizer,
      userId: ORGANIZER_ID,
      showToast,
    })

    await user.click(await screen.findByRole('button', { name: 'Cancel' }))

    const dialog = await screen.findByRole('dialog', { name: 'Cancel Event' })
    await user.click(within(dialog).getByRole('button', { name: 'Confirm Cancel' }))

    await waitFor(() => {
      expect(eventsService.cancel).toHaveBeenCalledWith(EVENT_ID, expect.any(AbortSignal))
    })
    expect(showToast).toHaveBeenCalledWith('Event cancelled successfully.', 'info')
    expect(await screen.findByText('Cancelled')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Edit' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Change Status' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Cancel' })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Delete' })).toBeInTheDocument()
  })

  it('confirms and deletes an event and navigates back to /events', async () => {
    const user = userEvent.setup()
    const showToast = vi.fn()
    vi.mocked(eventsService.getById).mockResolvedValue(
      buildEvent({ registeredCount: 0, remainingCapacity: 50 }),
    )
    vi.mocked(eventsService.remove).mockResolvedValue(null)

    renderEventDetailsPage({
      authenticated: true,
      role: UserRoleValues.Admin,
      userId: ADMIN_ID,
      showToast,
    })

    await user.click(await screen.findByRole('button', { name: 'Delete' }))

    const dialog = await screen.findByRole('dialog', { name: 'Delete Event' })
    await user.click(within(dialog).getByRole('button', { name: 'Delete Event' }))

    await waitFor(() => {
      expect(eventsService.remove).toHaveBeenCalledWith(EVENT_ID, expect.any(AbortSignal))
    })
    expect(showToast).toHaveBeenCalledWith('Event deleted successfully.', 'success')
    expect(await screen.findByText('Events List Page')).toBeInTheDocument()
  })

  it('shows backend error message inside DeleteEventModal when delete fails with 409', async () => {
    const user = userEvent.setup()
    vi.mocked(eventsService.getById).mockResolvedValue(buildEvent())
    vi.mocked(eventsService.remove).mockRejectedValue(
      new ApiError(
        'Cannot delete an event that has existing registrations. Cancel the event instead.',
        { statusCode: 409 },
      ),
    )

    renderEventDetailsPage({
      authenticated: true,
      role: UserRoleValues.Admin,
      userId: ADMIN_ID,
    })

    await user.click(await screen.findByRole('button', { name: 'Delete' }))
    const dialog = await screen.findByRole('dialog', { name: 'Delete Event' })
    await user.click(within(dialog).getByRole('button', { name: 'Delete Event' }))

    expect(
      await within(dialog).findByText(
        'Cannot delete an event that has existing registrations. Cancel the event instead.',
      ),
    ).toBeInTheDocument()
  })

  it('shows Attendees & Check-In link for Admin and owning Organizer, and hides it for Attendee and non-owning Organizer', async () => {
    vi.mocked(eventsService.getById).mockResolvedValue(buildEvent())

    const { unmount: unmountOrganizer } = renderEventDetailsPage({
      authenticated: true,
      role: UserRoleValues.Organizer,
      userId: ORGANIZER_ID,
    })

    const organizerLink = await screen.findByRole('link', {
      name: /Attendees & Check-In/i,
    })
    expect(organizerLink).toHaveAttribute('href', `/events/${EVENT_ID}/attendees`)
    unmountOrganizer()

    const { unmount: unmountAdmin } = renderEventDetailsPage({
      authenticated: true,
      role: UserRoleValues.Admin,
      userId: ADMIN_ID,
    })

    const adminLink = await screen.findByRole('link', {
      name: /Attendees & Check-In/i,
    })
    expect(adminLink).toHaveAttribute('href', `/events/${EVENT_ID}/attendees`)
    unmountAdmin()

    const { unmount: unmountOtherOrg } = renderEventDetailsPage({
      authenticated: true,
      role: UserRoleValues.Organizer,
      userId: OTHER_ORGANIZER_ID,
    })

    expect(await screen.findByText('React Architecture Summit')).toBeInTheDocument()
    expect(
      screen.queryByRole('link', { name: /Attendees & Check-In/i }),
    ).not.toBeInTheDocument()
    unmountOtherOrg()

    renderEventDetailsPage({
      authenticated: true,
      role: UserRoleValues.Attendee,
      userId: USER_ID,
    })

    expect(await screen.findByText('React Architecture Summit')).toBeInTheDocument()
    expect(
      screen.queryByRole('link', { name: /Attendees & Check-In/i }),
    ).not.toBeInTheDocument()
  })

  it('displays default event image for events with an online URL and no uploaded image, and shows fallback when neither exists', async () => {
    vi.mocked(eventsService.getById).mockResolvedValueOnce(
      buildEvent({
        isOnline: true,
        onlineUrl: 'https://meet.example.com/summit',
        imageUrl: null,
      }),
    )

    const { unmount } = renderEventDetailsPage({
      authenticated: false,
    })

    const coverImg = await screen.findByRole('img', {
      name: 'React Architecture Summit',
    })
    expect(coverImg.getAttribute('src')).toContain('default-event')
    unmount()

    vi.mocked(eventsService.getById).mockResolvedValueOnce(
      buildEvent({
        isOnline: false,
        onlineUrl: null,
        imageUrl: null,
      }),
    )

    renderEventDetailsPage({
      authenticated: false,
    })

    expect(await screen.findByText('React Architecture Summit')).toBeInTheDocument()
    expect(
      screen.queryByRole('img', { name: 'React Architecture Summit' }),
    ).not.toBeInTheDocument()
    expect(screen.getByText('No event image available')).toBeInTheDocument()
  })
})
