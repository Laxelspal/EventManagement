import type {
  Category,
  CreateCategoryRequest,
  UpdateCategoryRequest,
} from '../../types/api.types'

export interface CategoryFormValues {
  name: string
  description: string
  isActive: boolean
}

export type CategoryFormErrors = Partial<Record<keyof CategoryFormValues, string>>

export const INITIAL_CATEGORY_FORM_VALUES: CategoryFormValues = {
  name: '',
  description: '',
  isActive: true,
}

export function fromCategory(category: Category): CategoryFormValues {
  return {
    name: category.name ?? '',
    description: category.description ?? '',
    isActive: category.isActive ?? true,
  }
}

export function validateCategoryForm(values: CategoryFormValues): CategoryFormErrors {
  const errors: CategoryFormErrors = {}

  const name = values.name.trim()
  if (!name) {
    errors.name = 'Category name is required.'
  } else if (name.length > 100) {
    errors.name = 'Category name must be 100 characters or fewer.'
  } else if (!/[a-zA-Z0-9]/.test(name)) {
    errors.name = 'Category name must contain at least one letter or number.'
  }

  if (values.description.trim().length > 500) {
    errors.description = 'Description must be 500 characters or fewer.'
  }

  return errors
}

export function toCreateCategoryRequest(values: CategoryFormValues): CreateCategoryRequest {
  const description = values.description.trim()
  return {
    name: values.name.trim(),
    description: description ? description : null,
  }
}

export function toUpdateCategoryRequest(values: CategoryFormValues): UpdateCategoryRequest {
  return {
    ...toCreateCategoryRequest(values),
    isActive: values.isActive,
  }
}
