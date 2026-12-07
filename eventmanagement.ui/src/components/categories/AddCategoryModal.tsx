import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { useApiRequest } from '../../hooks/useApiRequest'
import { useToast } from '../../hooks/useToast'
import { categoriesService } from '../../services/categories.service'
import type {
  Category,
  CreateCategoryRequest,
  UpdateCategoryRequest,
} from '../../types/api.types'
import { Alert, Button, InputField, Modal, Spinner, TextareaField } from '../ui'
import {
  fromCategory,
  INITIAL_CATEGORY_FORM_VALUES,
  toCreateCategoryRequest,
  toUpdateCategoryRequest,
  validateCategoryForm,
  type CategoryFormErrors,
  type CategoryFormValues,
} from './categoryForm'

interface AddCategoryModalProps {
  open: boolean
  categoryId?: string | null
  onClose: () => void
  onSaved: (saved: Category) => void
}

export function AddCategoryModal({
  open,
  categoryId,
  onClose,
  onSaved,
}: AddCategoryModalProps) {
  const isEdit = Boolean(categoryId)
  const { showToast } = useToast()
  const [values, setValues] = useState<CategoryFormValues>(INITIAL_CATEGORY_FORM_VALUES)
  const [errors, setErrors] = useState<CategoryFormErrors>({})

  const {
    loading: loadingCategory,
    error: loadCategoryError,
    execute: loadCategoryDetails,
    reset: resetLoadCategory,
  } = useApiRequest<Category, [string]>((signal, id) =>
    categoriesService.getById(id, signal),
  )

  const {
    loading: submitting,
    error: submitError,
    execute: saveCategory,
    reset: resetSaveRequest,
  } = useApiRequest<
    Category,
    [CreateCategoryRequest | UpdateCategoryRequest, string | null]
  >((signal, payload, id) =>
    id
      ? categoriesService.update(id, payload as UpdateCategoryRequest, signal)
      : categoriesService.create(payload, signal),
  )

  useEffect(() => {
    if (!open || !categoryId) return

    void loadCategoryDetails(categoryId).then((details) => {
      if (details) {
        setValues(fromCategory(details))
        setErrors({})
      }
    })
  }, [open, categoryId, loadCategoryDetails])

  const resetForm = useCallback(() => {
    setValues(INITIAL_CATEGORY_FORM_VALUES)
    setErrors({})
    resetLoadCategory()
    resetSaveRequest()
  }, [resetLoadCategory, resetSaveRequest])

  const handleClose = useCallback(() => {
    if (submitting) return
    resetForm()
    onClose()
  }, [submitting, resetForm, onClose])

  const handleFieldChange = <K extends keyof CategoryFormValues>(
    field: K,
    value: CategoryFormValues[K],
  ) => {
    setValues((prev) => ({ ...prev, [field]: value }))
    setErrors((prev) => {
      if (!prev[field]) return prev
      const next = { ...prev }
      delete next[field]
      return next
    })
  }

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()

    const validationErrors = validateCategoryForm(values)
    if (Object.keys(validationErrors).length > 0) {
      setErrors(validationErrors)
      return
    }

    const payload = categoryId
      ? toUpdateCategoryRequest(values)
      : toCreateCategoryRequest(values)

    const saved = await saveCategory(payload, categoryId ?? null)
    if (saved) {
      showToast(
        isEdit ? 'Category updated successfully.' : 'Category created successfully.',
        'success',
      )
      resetForm()
      onClose()
      onSaved(saved)
    }
  }

  const isFormBlocked = loadingCategory || Boolean(loadCategoryError)

  return (
    <Modal
      open={open}
      title={isEdit ? 'Edit Category' : 'Add Category'}
      onClose={handleClose}
      closeDisabled={submitting}
      footer={
        <>
          <Button variant="secondary" onClick={handleClose} disabled={submitting}>
            Cancel
          </Button>
          <Button
            type="submit"
            form="add-category-form"
            variant="primary"
            disabled={isFormBlocked}
            loading={submitting}
            loadingText="Saving..."
          >
            {isEdit ? 'Save Changes' : 'Create Category'}
          </Button>
        </>
      }
    >
      {loadingCategory ? (
        <Spinner centered size="lg" label="Loading category details..." />
      ) : loadCategoryError ? (
        <Alert variant="error">{`Failed to load category details: ${loadCategoryError}`}</Alert>
      ) : (
        <form id="add-category-form" onSubmit={handleSubmit} noValidate className="space-y-4">
          {submitError && <Alert variant="error">{submitError}</Alert>}

          <InputField
            label="Category Name"
            placeholder="e.g. Technology"
            required
            maxLength={100}
            value={values.name}
            onChange={(e) => handleFieldChange('name', e.target.value)}
            error={errors.name}
          />

          <TextareaField
            label="Description"
            placeholder="Optional short description of this category..."
            rows={3}
            maxLength={500}
            value={values.description}
            onChange={(e) => handleFieldChange('description', e.target.value)}
            error={errors.description}
          />

          {isEdit && (
            <label className="inline-flex cursor-pointer items-center gap-2 text-sm font-medium text-slate-700">
              <input
                type="checkbox"
                className="h-4 w-4 rounded border-slate-300 text-blue-600 focus:ring-blue-500"
                checked={values.isActive}
                onChange={(e) => handleFieldChange('isActive', e.target.checked)}
              />
              Active category
            </label>
          )}
        </form>
      )}
    </Modal>
  )
}
