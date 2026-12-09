import { Button } from './Button'
import { Icon } from './Icon'

export interface PaginationProps {
  page: number
  pageSize: number
  totalPages: number
  totalCount?: number
  onPageChange: (page: number) => void
  onPageSizeChange?: (pageSize: number) => void
  pageSizeOptions?: number[]
  embedded?: boolean
}

const DEFAULT_PAGE_SIZES = [5, 10, 25, 50, 100]

function getVisiblePages(current: number, total: number): Array<number | 'ellipsis'> {
  if (total <= 5) {
    return Array.from({ length: total }, (_, index) => index + 1)
  }

  const pages: Array<number | 'ellipsis'> = [1]

  if (current > 3) {
    pages.push('ellipsis')
  }

  const start = Math.max(2, current - 1)
  const end = Math.min(total - 1, current + 1)
  for (let p = start; p <= end; p++) {
    pages.push(p)
  }

  if (current < total - 2) {
    pages.push('ellipsis')
  }

  pages.push(total)
  return pages
}

export function Pagination({
  page,
  pageSize,
  totalPages,
  onPageChange,
  onPageSizeChange,
  pageSizeOptions = DEFAULT_PAGE_SIZES,
  embedded = false,
}: PaginationProps) {
  const visiblePages = getVisiblePages(page, totalPages)
  const containerClass = embedded
    ? 'border-t border-line bg-surface px-4 py-2.5'
    : 'rounded-xl border border-line bg-surface px-4 py-2.5 shadow-xs'

  return (
    <nav
      aria-label="Pagination"
      className={`flex flex-wrap items-center gap-3 text-sm ${
        onPageSizeChange ? 'justify-between' : 'justify-end'
      } ${containerClass}`}
    >
      {onPageSizeChange && (
        <label className="inline-flex items-center gap-2 text-xs text-muted">
          <span>Rows</span>
          <select
            className="h-8 rounded-lg border border-line bg-page px-2 text-xs font-medium text-ink transition focus:border-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
            value={pageSize}
            onChange={(e) => onPageSizeChange(Number(e.target.value))}
            aria-label="Items per page"
          >
            {pageSizeOptions.map((size) => (
              <option key={size} value={size}>
                {size}
              </option>
            ))}
          </select>
        </label>
      )}

      <div className="flex flex-wrap items-center gap-1">
        <Button
          variant="ghost"
          size="sm"
          disabled={page <= 1}
          onClick={() => onPageChange(page - 1)}
          aria-label="Previous page"
        >
          <Icon name="chevronLeft" size={15} />
          <span>Previous</span>
        </Button>

        <div className="hidden items-center gap-1 sm:flex">
          {visiblePages.map((entry, idx) =>
            entry === 'ellipsis' ? (
              <span
                key={`ellipsis-${idx}`}
                className="px-1.5 text-xs text-muted select-none"
                aria-hidden="true"
              >
                …
              </span>
            ) : (
              <button
                key={entry}
                type="button"
                onClick={() => onPageChange(entry)}
                aria-current={entry === page ? 'page' : undefined}
                className={`inline-flex h-8 min-w-8 items-center justify-center rounded-lg px-2.5 text-xs font-medium transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary ${
                  entry === page
                    ? 'bg-primary text-surface shadow-xs'
                    : 'text-slate-600 hover:bg-slate-100 hover:text-slate-900'
                }`}
              >
                {entry}
              </button>
            ),
          )}
        </div>

        <span className="px-2 text-xs font-medium text-muted sm:hidden">
          {page} / {totalPages}
        </span>

        <Button
          variant="ghost"
          size="sm"
          disabled={page >= totalPages}
          onClick={() => onPageChange(page + 1)}
          aria-label="Next page"
        >
          <span>Next</span>
          <Icon name="chevronRight" size={15} />
        </Button>
      </div>
    </nav>
  )
}
