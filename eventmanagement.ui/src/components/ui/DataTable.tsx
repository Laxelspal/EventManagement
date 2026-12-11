import type { ReactNode } from 'react'
import { EmptyState } from './EmptyState'
import { Icon } from './Icon'
import { Spinner } from './Spinner'

export interface TableColumn<T> {
  key: string
  header: string
  sortKey?: string
  render: (row: T) => ReactNode
}

interface DataTableProps<T> {
  columns: TableColumn<T>[]
  rows: T[]
  getRowKey: (row: T) => string
  loading?: boolean
  sortBy?: string
  isDescending?: boolean
  onSortChange?: (sortKey: string) => void
  emptyTitle?: string
  emptyDescription?: string
  emptyAction?: ReactNode
  footer?: ReactNode
}

export function DataTable<T>({
  columns,
  rows,
  getRowKey,
  loading = false,
  sortBy,
  isDescending = false,
  onSortChange,
  emptyTitle = 'No records found',
  emptyDescription,
  emptyAction,
  footer,
}: DataTableProps<T>) {
  if (loading) {
    return (
      <div className="rounded-xl border border-line bg-surface p-8 shadow-xs">
        <Spinner centered size="lg" label="Loading..." />
      </div>
    )
  }

  if (rows.length === 0) {
    return (
      <EmptyState
        title={emptyTitle}
        description={emptyDescription}
        action={emptyAction}
      />
    )
  }

  return (
    <div className="overflow-hidden rounded-xl border border-line bg-surface shadow-xs">
      <div className="w-full overflow-x-auto">
        <table className="w-full border-collapse text-left text-sm">
        <thead>
          <tr>
            {columns.map((col) => {
              const isSortable = Boolean(col.sortKey && onSortChange)
              const isActiveSort =
                isSortable &&
                (sortBy === col.sortKey ||
                  sortBy === `${col.sortKey} asc` ||
                  sortBy === `${col.sortKey} desc`)

              const ariaSort: 'ascending' | 'descending' | 'none' | undefined =
                isSortable
                  ? isActiveSort
                    ? isDescending
                      ? 'descending'
                      : 'ascending'
                    : 'none'
                  : undefined

              return (
                <th
                  key={col.key}
                  scope="col"
                  aria-sort={ariaSort}
                  className="border-b border-line bg-head px-4 py-3 text-sm font-semibold text-slate-700"
                >
                  {isSortable ? (
                    <button
                      type="button"
                      onClick={() => onSortChange!(col.sortKey!)}
                      className={`group/sort inline-flex items-center gap-1.5 rounded-md bg-transparent p-0 text-left font-semibold transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary ${
                        isActiveSort
                          ? 'text-primary'
                          : 'text-slate-700 hover:text-slate-900'
                      }`}
                    >
                      <span>{col.header}</span>
                      {isActiveSort ? (
                        <Icon
                          name={isDescending ? 'arrowDown' : 'arrowUp'}
                          size={14}
                          className="text-primary"
                        />
                      ) : (
                        <span
                          aria-hidden="true"
                          className="inline-flex flex-col text-slate-400 opacity-60 transition-opacity group-hover/sort:opacity-100"
                        >
                          <svg
                            width={12}
                            height={12}
                            viewBox="0 0 16 16"
                            fill="none"
                            stroke="currentColor"
                            strokeWidth={1.75}
                            strokeLinecap="round"
                            strokeLinejoin="round"
                          >
                            <path d="M5.5 6L8 3.5L10.5 6" />
                            <path d="M5.5 10L8 12.5L10.5 10" />
                          </svg>
                        </span>
                      )}
                    </button>
                  ) : (
                    col.header
                  )}
                </th>
              )
            })}
          </tr>
        </thead>
        <tbody>
          {rows.map((row) => (
            <tr
              key={getRowKey(row)}
              className="group transition-colors hover:bg-slate-50/80"
            >
              {columns.map((col) => (
                <td
                  key={col.key}
                  className="border-b border-line px-4 py-3.5 align-middle group-last:border-b-0"
                >
                  {col.render(row)}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
      </div>
      {footer}
    </div>
  )
}
