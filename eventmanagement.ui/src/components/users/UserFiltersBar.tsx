import { useEffect, useState } from 'react'
import type { UserRole } from '../../types/api.types'
import { Button, Icon } from '../ui'
import { USER_ROLE_OPTIONS } from './userForm'

const DEBOUNCE_MS = 300

const SELECT_CLASS =
  'h-10 rounded-lg border border-line bg-surface px-3 text-sm text-ink shadow-xs transition-colors focus:border-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary dark:border-line-dark dark:bg-surface-dark dark:text-ink-dark dark:focus:border-primary-dark dark:focus-visible:ring-primary-dark'

interface UserFiltersBarProps {
  search: string
  roleFilter?: UserRole
  statusFilter?: boolean
  hasActiveFilters: boolean
  onSearch: (value: string) => void
  onRoleChange: (role?: UserRole) => void
  onStatusChange: (isActive?: boolean) => void
  onClearFilters: () => void
}

export function UserFiltersBar({
  search,
  roleFilter,
  statusFilter,
  hasActiveFilters,
  onSearch,
  onRoleChange,
  onStatusChange,
  onClearFilters,
}: UserFiltersBarProps) {
  const [inputValue, setInputValue] = useState(search)
  const [prevSearch, setPrevSearch] = useState(search)

  if (prevSearch !== search) {
    setPrevSearch(search)
    setInputValue(search)
  }

  useEffect(() => {
    const normalizedInput = inputValue.trim()
    const normalizedSearch = search.trim()
    if (normalizedInput === normalizedSearch) return

    const timer = window.setTimeout(() => {
      onSearch(normalizedInput)
    }, DEBOUNCE_MS)

    return () => window.clearTimeout(timer)
  }, [inputValue, search, onSearch])

  return (
    <div className="rounded-xl border border-line bg-surface p-3.5 shadow-xs dark:border-line-dark dark:bg-surface-dark">
      <div className="flex flex-col gap-3 lg:flex-row lg:items-center">
        <div className="flex h-10 min-h-10 flex-1 items-center gap-2 rounded-lg border border-line bg-page px-3 text-ink transition-colors focus-within:border-primary focus-within:ring-2 focus-within:ring-primary dark:border-line-dark dark:bg-page-dark dark:text-ink-dark dark:focus-within:border-primary-dark dark:focus-within:ring-primary-dark">
          <Icon name="search" size={16} className="text-muted dark:text-muted-dark" />
          <input
            type="search"
            value={inputValue}
            onChange={(e) => setInputValue(e.target.value)}
            placeholder="Search by name or email..."
            aria-label="Search by name or email..."
            className="w-full bg-transparent text-sm text-ink placeholder:text-muted focus:outline-none dark:text-ink-dark dark:placeholder:text-muted-dark"
          />
          {inputValue && (
            <button
              type="button"
              onClick={() => {
                setInputValue('')
                onSearch('')
              }}
              aria-label="Clear search"
              className="rounded p-0.5 text-muted hover:text-ink focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary dark:text-muted-dark dark:hover:text-ink-dark dark:focus-visible:ring-primary-dark"
            >
              <Icon name="x" size={14} />
            </button>
          )}
        </div>

        <div className="flex flex-wrap items-center gap-2.5">
          <select
            className={SELECT_CLASS}
            aria-label="Filter by role"
            value={roleFilter !== undefined ? String(roleFilter) : ''}
            onChange={(e) =>
              onRoleChange(
                e.target.value ? (Number(e.target.value) as UserRole) : undefined,
              )
            }
          >
            <option value="">All Roles</option>
            {USER_ROLE_OPTIONS.map((opt) => (
              <option key={opt.value} value={opt.value}>
                {opt.label}
              </option>
            ))}
          </select>

          <select
            className={SELECT_CLASS}
            aria-label="Filter by status"
            value={
              statusFilter === undefined ? '' : statusFilter ? 'active' : 'inactive'
            }
            onChange={(e) =>
              onStatusChange(
                e.target.value === '' ? undefined : e.target.value === 'active',
              )
            }
          >
            <option value="">All Statuses</option>
            <option value="active">Active</option>
            <option value="inactive">Inactive</option>
          </select>

          {hasActiveFilters && (
            <Button variant="ghost" size="sm" onClick={onClearFilters}>
              Clear filters
            </Button>
          )}
        </div>
      </div>
    </div>
  )
}
