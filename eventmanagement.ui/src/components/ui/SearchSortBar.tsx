import { useState, type FormEvent } from 'react'
import { Button } from './Button'
import type { SelectOption } from './FormControls'
import styles from './ui.module.css'

interface SearchSortBarProps {
  search?: string
  placeholder?: string
  sortBy?: string
  isDescending?: boolean
  sortOptions?: SelectOption[]
  onSearch: (value: string) => void
  onSortChange?: (sortBy: string, isDescending: boolean) => void
}

export function SearchSortBar({
  search = '',
  placeholder = 'Search...',
  sortBy = '',
  isDescending = false,
  sortOptions = [],
  onSearch,
  onSortChange,
}: SearchSortBarProps) {
  const [inputValue, setInputValue] = useState(search)

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault()
    onSearch(inputValue)
  }

  return (
    <div className={styles.toolbar}>
      <form className={styles.searchGroup} onSubmit={handleSubmit}>
        <input
          type="search"
          className={styles.input}
          value={inputValue}
          onChange={(e) => setInputValue(e.target.value)}
          placeholder={placeholder}
          aria-label={placeholder}
        />
        <Button type="submit" variant="secondary" size="sm">
          Search
        </Button>
      </form>

      {onSortChange && sortOptions.length > 0 && (
        <div className={styles.sortGroup}>
          <select
            className={styles.select}
            value={sortBy}
            onChange={(e) => onSortChange(e.target.value, isDescending)}
            aria-label="Sort by"
            style={{ width: 'auto' }}
          >
            {sortOptions.map((option) => (
              <option key={option.value} value={option.value}>
                Sort: {option.label}
              </option>
            ))}
          </select>
          <Button
            variant="secondary"
            size="sm"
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
