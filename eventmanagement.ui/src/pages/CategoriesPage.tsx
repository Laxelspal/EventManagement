import { useEffect, useMemo, useState } from 'react'
import { AddCategoryModal } from '../components/categories/AddCategoryModal'
import {
  Alert,
  Badge,
  Button,
  DataTable,
  Icon,
  Modal,
  Pagination,
  type TableColumn,
} from '../components/ui'
import { useApiRequest } from '../hooks/useApiRequest'
import { useToast } from '../hooks/useToast'
import { categoriesService } from '../services/categories.service'
import type { Category } from '../types/api.types'

type CategorySortKey = 'name' | 'description' | 'status'

export function CategoriesPage() {
  const { showToast } = useToast()
  const [isFormModalOpen, setIsFormModalOpen] = useState(false)
  const [editingCategoryId, setEditingCategoryId] = useState<string | null>(null)
  const [categoryToDelete, setCategoryToDelete] = useState<Category | null>(null)
  const [sortBy, setSortBy] = useState<CategorySortKey>('name')
  const [isDescending, setIsDescending] = useState(false)
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(10)

  const {
    data: categories,
    loading,
    error,
    execute: loadCategories,
  } = useApiRequest<Category[]>((signal) => categoriesService.getAll(true, signal))

  const {
    loading: deleting,
    error: deleteError,
    execute: deleteCategory,
    reset: resetDelete,
  } = useApiRequest<boolean, [string]>(async (signal, id) => {
    await categoriesService.remove(id, signal)
    return true
  })

  useEffect(() => {
    void loadCategories()
  }, [loadCategories])

  const sortedCategories = useMemo(() => {
    const list = [...(categories ?? [])]
    const direction = isDescending ? -1 : 1

    list.sort((a, b) => {
      if (sortBy === 'status') {
        const aVal = a.isActive ? 1 : 0
        const bVal = b.isActive ? 1 : 0
        if (aVal !== bVal) return (aVal - bVal) * direction
        return (a.name ?? '').localeCompare(b.name ?? '', undefined, {
          sensitivity: 'base',
        })
      }

      if (sortBy === 'description') {
        const cmp = (a.description ?? '').localeCompare(
          b.description ?? '',
          undefined,
          { sensitivity: 'base' },
        )
        return cmp * direction
      }

      return (
        (a.name ?? '').localeCompare(b.name ?? '', undefined, {
          sensitivity: 'base',
        }) * direction
      )
    })

    return list
  }, [categories, sortBy, isDescending])

  const totalCount = sortedCategories.length
  const totalPages = Math.max(1, Math.ceil(totalCount / pageSize))
  const currentPage = Math.min(page, totalPages)

  const paginatedCategories = useMemo(() => {
    const startIndex = (currentPage - 1) * pageSize
    return sortedCategories.slice(startIndex, startIndex + pageSize)
  }, [sortedCategories, currentPage, pageSize])

  const handleSortChange = (nextSortKey: string) => {
    const key = nextSortKey as CategorySortKey
    if (sortBy === key) {
      setIsDescending((prev) => !prev)
    } else {
      setSortBy(key)
      setIsDescending(false)
    }
    setPage(1)
  }

  const handlePageSizeChange = (nextSize: number) => {
    setPageSize(nextSize)
    setPage(1)
  }

  const openAddModal = () => {
    setEditingCategoryId(null)
    setIsFormModalOpen(true)
  }

  const openEditModal = (id: string) => {
    setEditingCategoryId(id)
    setIsFormModalOpen(true)
  }

  const closeFormModal = () => {
    setIsFormModalOpen(false)
    setEditingCategoryId(null)
  }

  const openDeleteModal = (category: Category) => {
    resetDelete()
    setCategoryToDelete(category)
  }

  const closeDeleteModal = () => {
    if (deleting) return
    resetDelete()
    setCategoryToDelete(null)
  }

  const handleConfirmDelete = async () => {
    if (!categoryToDelete?.id || deleting) return

    const deleted = await deleteCategory(categoryToDelete.id)
    if (deleted) {
      showToast('Category deleted successfully.', 'success')
      resetDelete()
      setCategoryToDelete(null)
      void loadCategories()
    }
  }

  const columns: TableColumn<Category>[] = [
    {
      key: 'name',
      header: 'Category',
      sortKey: 'name',
      render: (row) => (
        <div className="space-y-0.5">
          <div className="font-medium text-slate-900">{row.name}</div>
          {row.slug && <div className="text-xs text-slate-500">{row.slug}</div>}
        </div>
      ),
    },
    {
      key: 'description',
      header: 'Description',
      sortKey: 'description',
      render: (row) => (
        <span className="text-slate-600">{row.description?.trim() || '—'}</span>
      ),
    },
    {
      key: 'status',
      header: 'Status',
      sortKey: 'status',
      render: (row) => (
        <Badge
          tone={row.isActive ? 'success' : 'muted'}
          dot
          className="whitespace-nowrap"
        >
          {row.isActive ? 'Active' : 'Inactive'}
        </Badge>
      ),
    },
    {
      key: 'actions',
      header: 'Actions',
      render: (row) => (
        <div className="flex items-center gap-1.5">
          <Button
            variant="icon"
            size="sm"
            disabled={!row.id}
            onClick={() => row.id && openEditModal(row.id)}
            aria-label={`Edit ${row.name ?? 'category'}`}
            title="Edit category"
          >
            <Icon name="edit" size={15} />
          </Button>
          <Button
            variant="icon"
            size="sm"
            disabled={!row.id || deleting}
            onClick={() => openDeleteModal(row)}
            aria-label={`Delete ${row.name ?? 'category'}`}
            title="Delete category"
            className="hover:enabled:border-red-200 hover:enabled:bg-red-50 hover:enabled:text-red-600"
          >
            <Icon name="trash" size={15} />
          </Button>
        </div>
      ),
    },
  ]

  return (
    <div className="space-y-6">
      <header className="flex flex-wrap items-center justify-between gap-4">
        <div className="space-y-1">
          <h1 className="text-2xl font-semibold tracking-tight text-slate-900 sm:text-3xl">
            Categories
          </h1>
          <p className="text-sm text-slate-500">
            View existing event categories or create a new category.
          </p>
        </div>
        <Button variant="primary" onClick={openAddModal}>
          + Add Category
        </Button>
      </header>

      {error && (
        <Alert variant="error">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <span>{error}</span>
            <Button
              variant="secondary"
              size="sm"
              onClick={() => void loadCategories()}
            >
              Retry
            </Button>
          </div>
        </Alert>
      )}

      <DataTable
        columns={columns}
        rows={paginatedCategories}
        getRowKey={(row) => row.id ?? row.slug ?? String(row.name)}
        loading={loading}
        sortBy={sortBy}
        isDescending={isDescending}
        onSortChange={handleSortChange}
        emptyTitle="No categories found"
        emptyDescription="Get started by creating your first event category."
        emptyAction={
          <Button variant="primary" onClick={openAddModal}>
            Add Category
          </Button>
        }
        footer={
          totalCount > 0 ? (
            <Pagination
              embedded
              page={currentPage}
              totalPages={totalPages}
              pageSize={pageSize}
              onPageChange={setPage}
              onPageSizeChange={handlePageSizeChange}
            />
          ) : undefined
        }
      />

      <AddCategoryModal
        open={isFormModalOpen}
        categoryId={editingCategoryId}
        onClose={closeFormModal}
        onSaved={() => void loadCategories()}
      />

      <Modal
        open={Boolean(categoryToDelete)}
        title="Delete Category"
        onClose={closeDeleteModal}
        cancelLabel="Cancel"
        submitLabel="Delete"
        submitVariant="danger"
        submitLoading={deleting}
        submitLoadingText="Deleting..."
        onSubmit={() => void handleConfirmDelete()}
      >
        <div className="space-y-3">
          {deleteError && <Alert variant="error">{deleteError}</Alert>}
          <p className="m-0 text-sm text-slate-700">
            Are you sure you want to delete{' '}
            <span className="font-semibold text-slate-900">
              {categoryToDelete?.name ?? 'this category'}
            </span>
            ? This action cannot be undone.
          </p>
        </div>
      </Modal>
    </div>
  )
}
