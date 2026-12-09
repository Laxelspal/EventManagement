import { useEffect, useState, type ReactNode } from 'react'
import { Button } from './Button'
import { CONTROL_BASE_CLASS } from './controlClasses'
import type { SelectOption } from './FormControls'

const DEFAULT_DEBOUNCE_MS = 450

interface SearchSortBarProps {
  search?: string
  placeholder?: string
  debounceMs?: number
  sortBy?: string
  isDescending?: boolean
  sortOptions?: SelectOption[]
  filters?: ReactNode
  variant?: 'default' | 'toolbar'
  onSearch: (value: string) => void
  onSortChange?: (sortBy: string, isDescending: boolean) => void
}

export function SearchSortBar({
  search = '',
  placeholder = 'Search...',
  debounceMs = DEFAULT_DEBOUNCE_MS,
  sortBy = '',
  isDescending = false,
  sortOptions = [],
  filters,
  variant = 'default',
  onSearch,
  onSortChange,
}: SearchSortBarProps) {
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
    }, debounceMs)

    return () => window.clearTimeout(timer)
  }, [inputValue, search, debounceMs, onSearch])

  const isToolbar = variant === 'toolbar'

  return (
    <div
      className={
        isToolbar
          ? 'flex flex-col gap-3 sm:flex-row sm:items-center'
          : 'mb-4 flex flex-wrap items-center justify-between gap-3'
      }
    >
      <div
        className={
          isToolbar
            ? 'flex h-[42px] min-h-[42px] w-full items-center gap-2 rounded-[10px] border border-slate-200 bg-white px-3 text-slate-900 transition focus-within:border-blue-600 focus-within:ring-3 focus-within:ring-blue-600/15 sm:flex-1'
            : 'flex max-w-[380px] flex-1 basis-[240px] items-center gap-2 rounded-md border border-slate-200 bg-white px-2.5 py-2 text-slate-900 transition focus-within:border-blue-600 focus-within:ring-3 focus-within:ring-blue-600/15'
        }
      >
        <svg
          className="h-4 w-4 shrink-0 text-slate-400"
          viewBox="0 0 20 20"
          fill="none"
          stroke="currentColor"
          strokeWidth={1.75}
          aria-hidden="true"
        >
          <path
            strokeLinecap="round"
            strokeLinejoin="round"
            d="M17.5 17.5l-3.625-3.625M15.833 9.167a6.667 6.667 0 11-13.333 0 6.667 6.667 0 0113.333 0z"
          />
        </svg>
        <input
          type="search"
          className="w-full bg-transparent text-sm text-slate-900 placeholder:text-slate-400 focus:outline-none"
          value={inputValue}
          onChange={(e) => setInputValue(e.target.value)}
          placeholder={placeholder}
          aria-label={placeholder}
        />
      </div>

      {filters && <div className="flex flex-wrap items-center gap-2">{filters}</div>}

      {onSortChange && sortOptions.length > 0 && (
        <div
          className={
            isToolbar
              ? 'flex flex-col gap-2.5 sm:flex-row sm:items-center'
              : 'flex items-center gap-2'
          }
        >
          <select
            className={
              isToolbar
                ? 'h-[42px] w-full rounded-[10px] border border-slate-200 bg-white px-3 text-sm text-slate-900 transition focus:border-blue-600 focus:outline-none focus:ring-3 focus:ring-blue-600/15 sm:w-auto'
                : `${CONTROL_BASE_CLASS} w-auto`
            }
            value={sortBy}
            onChange={(e) => onSortChange(e.target.value, isDescending)}
            aria-label="Sort by"
          >
            {sortOptions.map((option) => (
              <option key={option.value} value={option.value}>
                Sort: {option.label}
              </option>
            ))}
          </select>
          <Button
            variant="secondary"
            size={isToolbar ? 'md' : 'sm'}
            className={
              isToolbar
                ? 'h-[42px] w-full shrink-0 rounded-[10px] border-slate-200 px-3.5 sm:w-auto'
                : undefined
            }
            onClick={() => onSortChange(sortBy || sortOptions[0].value, !isDescending)}
            aria-label={isDescending ? 'Sort ascending' : 'Sort descending'}
          >
            {isDescending ? '↓ Desc' : '↑ Asc'}
          </Button>
        </div>
      )}
    </div>
  )
}
