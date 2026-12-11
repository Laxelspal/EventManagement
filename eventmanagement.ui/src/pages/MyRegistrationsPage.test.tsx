import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ToastContext, type ToastContextValue } from '../context/toastContext'
import { registrationsService } from '../services/registrations.service'
import {
  EventStatusValues,
  RegistrationStatusValues,
  type RegistrationItem,
} from '../types/api.types'
import { MyRegistrationsPage } from './MyRegistrationsPage'

vi.mock('../services/registrations.service', () => ({
  registrationsService: {
    getMyRegistrations: vi.fn(),
    cancel: vi.fn(),
  },
}))

vi.mock('../services/payments.service', () => ({
  paymentsService: {
    simulate: vi.fn(),
  },
}))

function buildRegistration(
  index: number,
  overrides: Partial<RegistrationItem> = {},
): RegistrationItem {
  return {
    id: `00000000-0000-0000-0000-${String(index).padStart(12, '0')}`,
    eventId: `11111111-1111-1111-1111-${String(index).padStart(12, '0')}`,
    eventTitle: `Conference ${index}`,
    eventSlug: `conference-${index}`,
    eventStartAtUtc: new Date(Date.now() + index * 86400_000).toISOString(),
    eventEndAtUtc: new Date(Date.now() + index * 86400_000 + 3600_000).toISOString(),
    venueName: `Hall ${index}`,
    city: 'Seattle',
    isOnline: false,
    eventStatus: EventStatusValues.Published,
    currency: 'USD',
    userId: 'aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee',
    attendeeFullName: 'Bob Attendee',
    attendeeEmail: 'bob@eventms.local',
    ticketCode: `TKT-20261209-000${index}`,
    unitPrice: index % 2 === 0 ? 49.99 : 0,
    status:
      index === 1
        ? RegistrationStatusValues.Confirmed
        : index === 2
          ? RegistrationStatusValues.Pending
          : RegistrationStatusValues.Cancelled,
    registeredAtUtc: new Date().toISOString(),
    ...overrides,
  }
}

function renderPage() {
  const toastValue: ToastContextValue = {
    showToast: vi.fn(),
    dismissToast: vi.fn(),
  }

  return render(
    <ToastContext.Provider value={toastValue}>
      <MemoryRouter>
        <MyRegistrationsPage />
      </MemoryRouter>
    </ToastContext.Provider>,
  )
}

describe('MyRegistrationsPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('removes status filter, sort dropdown, and order toggle while displaying pill status badges', async () => {
    vi.mocked(registrationsService.getMyRegistrations).mockResolvedValue({
      totalCount: 3,
      items: [buildRegistration(1), buildRegistration(2), buildRegistration(3)],
    })

    renderPage()

    expect(await screen.findByText('Conference 1')).toBeInTheDocument()

    // Removed controls are not present
    expect(
      screen.queryByLabelText('Filter by registration status'),
    ).not.toBeInTheDocument()
    expect(screen.queryByLabelText('Sort by')).not.toBeInTheDocument()
    expect(
      screen.queryByRole('button', { name: /Sort (ascending|descending)/i }),
    ).not.toBeInTheDocument()

    // Status pill badges render clearly
    expect(screen.getByText('Confirmed')).toBeInTheDocument()
    expect(screen.getByText('Pending Payment')).toBeInTheDocument()
    expect(screen.getByText('Cancelled')).toBeInTheDocument()
  })

  it('sorts ascending on first column header click and descending on second click', async () => {
    const user = userEvent.setup()
    vi.mocked(registrationsService.getMyRegistrations).mockResolvedValue({
      totalCount: 2,
      items: [buildRegistration(1), buildRegistration(2)],
    })

    renderPage()
    expect(await screen.findByText('Conference 1')).toBeInTheDocument()

    const eventStartsHeader = screen.getByRole('columnheader', {
      name: 'Event Starts',
    })
    expect(eventStartsHeader).toHaveAttribute('aria-sort', 'none')

    // First click -> ascending
    await user.click(screen.getByRole('button', { name: 'Event Starts' }))

    await waitFor(() => {
      expect(registrationsService.getMyRegistrations).toHaveBeenLastCalledWith(
        expect.objectContaining({
          SortBy: 'Event.StartAtUtc asc',
          IsDescending: false,
          Skip: 0,
        }),
        expect.any(AbortSignal),
      )
    })
    expect(
      screen.getByRole('columnheader', { name: 'Event Starts' }),
    ).toHaveAttribute('aria-sort', 'ascending')

    // Second click -> descending
    await user.click(screen.getByRole('button', { name: 'Event Starts' }))

    await waitFor(() => {
      expect(registrationsService.getMyRegistrations).toHaveBeenLastCalledWith(
        expect.objectContaining({
          SortBy: 'Event.StartAtUtc desc',
          IsDescending: true,
          Skip: 0,
        }),
        expect.any(AbortSignal),
      )
    })
    expect(
      screen.getByRole('columnheader', { name: 'Event Starts' }),
    ).toHaveAttribute('aria-sort', 'descending')
  })

  it('navigates pages and supports page size 5 inside the unified table pagination footer', async () => {
    const user = userEvent.setup()
    vi.mocked(registrationsService.getMyRegistrations).mockResolvedValue({
      totalCount: 25,
      items: [buildRegistration(1), buildRegistration(2)],
    })

    renderPage()
    expect(await screen.findByText('Conference 1')).toBeInTheDocument()

    // Unnecessary "Showing ..." text is removed
    expect(screen.queryByText(/Showing \d+/i)).not.toBeInTheDocument()

    const pagination = screen.getByRole('navigation', { name: 'Pagination' })
    expect(pagination).toBeInTheDocument()

    // Page size 5 is available and updates API query
    const pageSizeSelect = screen.getByLabelText('Items per page')
    expect(screen.getByRole('option', { name: '5' })).toBeInTheDocument()
    await user.selectOptions(pageSizeSelect, '5')

    await waitFor(() => {
      expect(registrationsService.getMyRegistrations).toHaveBeenLastCalledWith(
        expect.objectContaining({ Skip: 0, Take: 5 }),
        expect.any(AbortSignal),
      )
    })

    // Next page advances Skip by current page size (5)
    await user.click(screen.getByRole('button', { name: 'Next page' }))

    await waitFor(() => {
      expect(registrationsService.getMyRegistrations).toHaveBeenLastCalledWith(
        expect.objectContaining({ Skip: 5, Take: 5 }),
        expect.any(AbortSignal),
      )
    })
  })
})
