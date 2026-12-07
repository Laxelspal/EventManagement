import { useEffect, useState } from 'react'
import { AddCategoryModal } from '../components/categories/AddCategoryModal'
import { Alert, Button, DataTable, Modal, type TableColumn } from '../components/ui'
import { useApiRequest } from '../hooks/useApiRequest'
import { useToast } from '../hooks/useToast'
import { categoriesService } from '../services/categories.service'
import type { Category } from '../types/api.types'

function formatDateTime(value?: string): string {
  if (!value) return '—'
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? '—' : date.toLocaleString()
}

export function CategoriesPage() {
  const { showToast } = useToast()
  const [isFormModalOpen, setIsFormModalOpen] = useState(false)
  const [editingCategoryId, setEditingCategoryId] = useState<string | null>(null)
  const [categoryToDelete, setCategoryToDelete] = useState<Category | null>(null)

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
      render: (row) => (
        <div>
          <div className="font-medium text-slate-900">{row.name}</div>
          {row.slug && <div className="text-xs text-slate-500">{row.slug}</div>}
        </div>
      ),
    },
    {
      key: 'description',
      header: 'Description',
      render: (row) => (
        <span className="text-slate-600">{row.description?.trim() || '—'}</span>
      ),
    },
    {
      key: 'status',
      header: 'Status',
      render: (row) => (
        <span
          className={`inline-flex rounded-full px-2.5 py-0.5 text-xs font-medium ${
            row.isActive
              ? 'bg-emerald-50 text-emerald-700'
              : 'bg-slate-100 text-slate-700'
          }`}
        >
          {row.isActive ? 'Active' : 'Inactive'}
        </span>
      ),
    },
    {
      key: 'createdAt',
      header: 'Created',
      render: (row) => formatDateTime(row.createdAt),
    },
    {
      key: 'actions',
      header: 'Actions',
      render: (row) => (
        <div className="flex items-center gap-2">
          <Button
            variant="secondary"
            size="sm"
            disabled={!row.id}
            onClick={() => row.id && openEditModal(row.id)}
          >
            Edit
          </Button>
          <Button
            variant="danger"
            size="sm"
            disabled={!row.id || deleting}
            onClick={() => openDeleteModal(row)}
          >
            Delete
          </Button>
        </div>
      ),
    },
  ]

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-semibold text-slate-900">Categories</h1>
          <p className="text-sm text-slate-500">
            View existing event categories or create a new category.
          </p>
        </div>
        <Button variant="primary" onClick={openAddModal}>
          + Add Category
        </Button>
      </div>

      {error && (
        <div className="space-y-2">
          <Alert variant="error">{error}</Alert>
          <Button variant="secondary" size="sm" onClick={() => void loadCategories()}>
            Retry
          </Button>
        </div>
      )}

      <DataTable
        columns={columns}
        rows={categories ?? []}
        getRowKey={(row) => row.id ?? row.slug ?? String(row.name)}
        loading={loading}
        emptyTitle="No categories found"
        emptyDescription="Get started by creating your first event category."
        emptyAction={
          <Button variant="primary" onClick={openAddModal}>
            Add Category
          </Button>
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
        closeDisabled={deleting}
        footer={
          <>
            <Button variant="secondary" onClick={closeDeleteModal} disabled={deleting}>
              Cancel
            </Button>
            <Button
              variant="danger"
              onClick={handleConfirmDelete}
              loading={deleting}
              loadingText="Deleting..."
            >
              Delete
            </Button>
          </>
        }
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
