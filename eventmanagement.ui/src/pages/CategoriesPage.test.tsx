import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ToastContext, type ToastContextValue } from '../context/toastContext'
import { categoriesService } from '../services/categories.service'
import type { Category } from '../types/api.types'
import { CategoriesPage } from './CategoriesPage'

vi.mock('../services/categories.service', () => ({
  categoriesService: {
    getAll: vi.fn(),
    getById: vi.fn(),
    create: vi.fn(),
    update: vi.fn(),
    remove: vi.fn(),
  },
}))

function buildCategories(count: number): Category[] {
  return Array.from({ length: count }, (_, idx) => {
    const num = idx + 1
    return {
      id: `00000000-0000-0000-0000-${String(num).padStart(12, '0')}`,
      name: `Category ${String(num).padStart(2, '0')}`,
      slug: `category-${num}`,
      description: `Description ${num}`,
      isActive: num % 2 === 1,
      createdAt: new Date(Date.now() - num * 86400_000).toISOString(),
    }
  })
}

function renderCategoriesPage() {
  const toastValue: ToastContextValue = {
    showToast: vi.fn(),
    dismissToast: vi.fn(),
  }

  return render(
    <ToastContext.Provider value={toastValue}>
      <CategoriesPage />
    </ToastContext.Provider>,
  )
}

describe('CategoriesPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('removes Created column, renders pill status badges, and uses icon buttons with tooltips', async () => {
    vi.mocked(categoriesService.getAll).mockResolvedValue(buildCategories(2))

    renderCategoriesPage()

    expect(await screen.findByText('Category 01')).toBeInTheDocument()

    // Created column is removed
    expect(
      screen.queryByRole('columnheader', { name: 'Created' }),
    ).not.toBeInTheDocument()

    // Pill status badges render
    expect(screen.getByText('Active')).toBeInTheDocument()
    expect(screen.getByText('Inactive')).toBeInTheDocument()

    // Edit & Delete icon buttons have accessible labels and tooltips
    const editBtn = screen.getByRole('button', { name: 'Edit Category 01' })
    const deleteBtn = screen.getByRole('button', { name: 'Delete Category 01' })
    expect(editBtn).toHaveAttribute('title', 'Edit category')
    expect(deleteBtn).toHaveAttribute('title', 'Delete category')
  })

  it('supports ascending and descending column sorting', async () => {
    const user = userEvent.setup()
    vi.mocked(categoriesService.getAll).mockResolvedValue([
      {
        id: '1',
        name: 'Beta',
        slug: 'beta',
        description: 'Second',
        isActive: true,
      },
      {
        id: '2',
        name: 'Alpha',
        slug: 'alpha',
        description: 'First',
        isActive: false,
      },
    ])

    renderCategoriesPage()
    expect(await screen.findByText('Alpha')).toBeInTheDocument()

    // Default sort is Category ascending -> Alpha before Beta
    const categoryHeader = screen.getByRole('columnheader', { name: 'Category' })
    expect(categoryHeader).toHaveAttribute('aria-sort', 'ascending')

    let rows = screen.getAllByRole('row').slice(1)
    expect(within(rows[0]).getByText('Alpha')).toBeInTheDocument()
    expect(within(rows[1]).getByText('Beta')).toBeInTheDocument()

    // Click Category header -> toggles to descending -> Beta before Alpha
    await user.click(screen.getByRole('button', { name: 'Category' }))
    expect(
      screen.getByRole('columnheader', { name: 'Category' }),
    ).toHaveAttribute('aria-sort', 'descending')

    rows = screen.getAllByRole('row').slice(1)
    expect(within(rows[0]).getByText('Beta')).toBeInTheDocument()
    expect(within(rows[1]).getByText('Alpha')).toBeInTheDocument()
  })

  it('paginates categories using the unified reusable Pagination component including page size 5', async () => {
    const user = userEvent.setup()
    vi.mocked(categoriesService.getAll).mockResolvedValue(buildCategories(7))

    renderCategoriesPage()
    expect(await screen.findByText('Category 01')).toBeInTheDocument()

    // Switch page size to 5
    await user.selectOptions(screen.getByLabelText('Items per page'), '5')

    expect(screen.getByText('Category 05')).toBeInTheDocument()
    expect(screen.queryByText('Category 06')).not.toBeInTheDocument()

    // Navigate to page 2
    await user.click(screen.getByRole('button', { name: 'Next page' }))

    expect(screen.getByText('Category 06')).toBeInTheDocument()
    expect(screen.getByText('Category 07')).toBeInTheDocument()
    expect(screen.queryByText('Category 01')).not.toBeInTheDocument()
  })
})
