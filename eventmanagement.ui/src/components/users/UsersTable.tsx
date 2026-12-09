import type { ReactNode } from 'react'
import type { UserSortField } from '../../hooks/useUserManagement'
import {
  UserRoleValues,
  type UserRole,
  type UserSummary,
} from '../../types/api.types'
import { Avatar, Badge, Button, Icon, type AvatarTone, type BadgeTone } from '../ui'

interface UsersTableProps {
  users: UserSummary[]
  currentUserId: string | null
  loading: boolean
  updatingStatus: boolean
  sortBy: UserSortField
  isDescending: boolean
  hasActiveFilters: boolean
  onToggleSort: (field: UserSortField) => void
  onViewUser: (id: string) => void
  onEditUser: (id: string) => void
  onToggleUserStatus: (user: UserSummary) => void
  onClearFilters: () => void
  footer?: ReactNode
}

function getRoleMeta(role?: UserRole): {
  label: string
  badgeTone: BadgeTone
  avatarTone: AvatarTone
} {
  switch (role) {
    case UserRoleValues.Admin:
      return { label: 'Admin', badgeTone: 'admin', avatarTone: 'admin' }
    case UserRoleValues.Organizer:
      return { label: 'Organizer', badgeTone: 'primary', avatarTone: 'primary' }
    default:
      return { label: 'Attendee', badgeTone: 'neutral', avatarTone: 'neutral' }
  }
}

function formatDate(value?: string): string {
  if (!value) return '—'
  const date = new Date(value)
  return Number.isNaN(date.getTime())
    ? '—'
    : date.toLocaleDateString(undefined, {
        year: 'numeric',
        month: 'short',
        day: 'numeric',
      })
}

function SortableHeaderCell({
  label,
  field,
  activeField,
  isDescending,
  onToggle,
}: {
  label: string
  field: UserSortField
  activeField: UserSortField
  isDescending: boolean
  onToggle: (field: UserSortField) => void
}) {
  const isActive = activeField === field
  const ariaSort: 'ascending' | 'descending' | 'none' = isActive
    ? isDescending
      ? 'descending'
      : 'ascending'
    : 'none'

  return (
    <th
      scope="col"
      aria-sort={ariaSort}
      className="border-b border-line bg-head px-4 py-3 text-sm font-semibold text-slate-700 dark:border-line-dark dark:bg-head-dark dark:text-ink-dark"
    >
      <button
        type="button"
        onClick={() => onToggle(field)}
        className={`group/sort inline-flex items-center gap-1.5 rounded-md bg-transparent p-0 text-left font-semibold transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary dark:focus-visible:ring-primary-dark ${
          isActive
            ? 'text-primary dark:text-primary-dark'
            : 'text-slate-700 hover:text-slate-900 dark:text-ink-dark dark:hover:text-white'
        }`}
      >
        <span>{label}</span>
        {isActive ? (
          <Icon
            name={isDescending ? 'arrowDown' : 'arrowUp'}
            size={14}
            className="text-primary dark:text-primary-dark"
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
    </th>
  )
}

export function UsersTable({
  users,
  currentUserId,
  loading,
  updatingStatus,
  sortBy,
  isDescending,
  hasActiveFilters,
  onToggleSort,
  onViewUser,
  onEditUser,
  onToggleUserStatus,
  onClearFilters,
  footer,
}: UsersTableProps) {
  if (!loading && users.length === 0) {
    return (
      <div className="flex flex-col items-center justify-center gap-3 rounded-xl border border-line bg-surface px-6 py-12 text-center shadow-sm dark:border-line-dark dark:bg-surface-dark">
        <div className="flex h-11 w-11 items-center justify-center rounded-full bg-neutral-soft text-muted dark:bg-neutral-soft-dark dark:text-muted-dark">
          <Icon name="users" size={20} />
        </div>
        <div className="space-y-1">
          <h3 className="m-0 text-base font-semibold text-ink dark:text-ink-dark">
            {hasActiveFilters ? 'No matching users' : 'No users found'}
          </h3>
          <p className="m-0 max-w-md text-sm text-muted dark:text-muted-dark">
            {hasActiveFilters
              ? 'No users matched your current search or filter criteria.'
              : 'There are no users registered yet.'}
          </p>
        </div>
        {hasActiveFilters && (
          <Button variant="ghost" size="sm" onClick={onClearFilters}>
            Clear filters
          </Button>
        )}
      </div>
    )
  }

  return (
    <div className="overflow-hidden rounded-xl border border-line bg-surface shadow-xs dark:border-line-dark dark:bg-surface-dark">
      <div className="overflow-x-auto">
        <table className="w-full border-collapse text-left text-sm">
          <thead>
            <tr>
              <SortableHeaderCell
                label="User"
                field="fullName"
                activeField={sortBy}
                isDescending={isDescending}
                onToggle={onToggleSort}
              />
              <th
                scope="col"
                className="border-b border-line bg-head px-4 py-3 text-sm font-semibold text-slate-700 dark:border-line-dark dark:bg-head-dark dark:text-ink-dark"
              >
                Phone
              </th>
              <SortableHeaderCell
                label="Role"
                field="role"
                activeField={sortBy}
                isDescending={isDescending}
                onToggle={onToggleSort}
              />
              <SortableHeaderCell
                label="Status"
                field="isActive"
                activeField={sortBy}
                isDescending={isDescending}
                onToggle={onToggleSort}
              />
              <SortableHeaderCell
                label="Joined"
                field="createdAt"
                activeField={sortBy}
                isDescending={isDescending}
                onToggle={onToggleSort}
              />
              <th
                scope="col"
                className="border-b border-line bg-head px-4 py-3 text-right text-sm font-semibold text-slate-700 dark:border-line-dark dark:bg-head-dark dark:text-ink-dark"
              >
                Actions
              </th>
            </tr>
          </thead>

          <tbody className="divide-y divide-line dark:divide-line-dark">
            {loading
              ? Array.from({ length: 5 }, (_, index) => (
                  <tr key={`skeleton-${index}`} aria-hidden="true">
                    <td className="px-4 py-3.5">
                      <div className="flex items-center gap-3">
                        <div className="h-9 w-9 animate-pulse rounded-full bg-neutral-soft motion-reduce:animate-none dark:bg-neutral-soft-dark" />
                        <div className="space-y-1.5">
                          <div className="h-3.5 w-32 animate-pulse rounded bg-neutral-soft motion-reduce:animate-none dark:bg-neutral-soft-dark" />
                          <div className="h-3 w-44 animate-pulse rounded bg-neutral-soft motion-reduce:animate-none dark:bg-neutral-soft-dark" />
                        </div>
                      </div>
                    </td>
                    <td className="px-4 py-3.5">
                      <div className="h-3.5 w-24 animate-pulse rounded bg-neutral-soft motion-reduce:animate-none dark:bg-neutral-soft-dark" />
                    </td>
                    <td className="px-4 py-3.5">
                      <div className="h-5 w-16 animate-pulse rounded-full bg-neutral-soft motion-reduce:animate-none dark:bg-neutral-soft-dark" />
                    </td>
                    <td className="px-4 py-3.5">
                      <div className="h-5 w-16 animate-pulse rounded-full bg-neutral-soft motion-reduce:animate-none dark:bg-neutral-soft-dark" />
                    </td>
                    <td className="px-4 py-3.5">
                      <div className="h-3.5 w-20 animate-pulse rounded bg-neutral-soft motion-reduce:animate-none dark:bg-neutral-soft-dark" />
                    </td>
                    <td className="px-4 py-3.5">
                      <div className="ml-auto flex justify-end gap-1.5">
                        <div className="h-8 w-8 animate-pulse rounded-lg bg-neutral-soft motion-reduce:animate-none dark:bg-neutral-soft-dark" />
                        <div className="h-8 w-8 animate-pulse rounded-lg bg-neutral-soft motion-reduce:animate-none dark:bg-neutral-soft-dark" />
                        <div className="h-8 w-8 animate-pulse rounded-lg bg-neutral-soft motion-reduce:animate-none dark:bg-neutral-soft-dark" />
                      </div>
                    </td>
                  </tr>
                ))
              : users.map((user) => {
                  const isSelf = Boolean(user.id && currentUserId === user.id)
                  const canToggle = Boolean(user.id) && !(isSelf && user.isActive)
                  const roleMeta = getRoleMeta(user.role)
                  const displayName = user.fullName?.trim() || user.email || 'Unnamed user'

                  return (
                    <tr
                      key={user.id ?? user.email ?? displayName}
                      className="transition-colors hover:bg-head/60 dark:hover:bg-head-dark/60"
                    >
                      <td className="px-4 py-3.5">
                        <div className="flex items-center gap-3">
                          <Avatar
                            name={user.fullName}
                            email={user.email}
                            tone={roleMeta.avatarTone}
                          />
                          <div className="min-w-0">
                            <div className="flex items-center gap-1.5">
                              {user.id ? (
                                <button
                                  type="button"
                                  onClick={() => onViewUser(user.id!)}
                                  className="truncate rounded bg-transparent p-0 text-left font-medium text-ink transition-colors hover:text-primary hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary dark:text-ink-dark dark:hover:text-primary-dark dark:focus-visible:ring-primary-dark"
                                >
                                  {displayName}
                                </button>
                              ) : (
                                <span className="truncate font-medium text-ink dark:text-ink-dark">
                                  {displayName}
                                </span>
                              )}
                              {isSelf && <Badge tone="muted">You</Badge>}
                            </div>
                            <div className="truncate text-xs text-muted dark:text-muted-dark">
                              {user.email}
                            </div>
                          </div>
                        </div>
                      </td>

                      <td className="whitespace-nowrap px-4 py-3.5 text-muted dark:text-muted-dark">
                        {user.phoneNumber?.trim() || '—'}
                      </td>

                      <td className="whitespace-nowrap px-4 py-3.5">
                        <Badge tone={roleMeta.badgeTone}>{roleMeta.label}</Badge>
                      </td>

                      <td className="whitespace-nowrap px-4 py-3.5">
                        <Badge tone={user.isActive ? 'success' : 'muted'} dot>
                          {user.isActive ? 'Active' : 'Inactive'}
                        </Badge>
                      </td>

                      <td className="whitespace-nowrap px-4 py-3.5 text-muted dark:text-muted-dark">
                        {formatDate(user.createdAt)}
                      </td>

                      <td className="whitespace-nowrap px-4 py-3.5">
                        <div className="flex items-center justify-end gap-1.5">
                          <Button
                            variant="icon"
                            size="sm"
                            disabled={!user.id}
                            onClick={() => user.id && onViewUser(user.id)}
                            aria-label={`View ${displayName}`}
                            title="View details"
                          >
                            <Icon name="eye" size={15} />
                          </Button>
                          <Button
                            variant="icon"
                            size="sm"
                            disabled={!user.id}
                            onClick={() => user.id && onEditUser(user.id)}
                            aria-label={`Edit ${displayName}`}
                            title="Edit user"
                          >
                            <Icon name="edit" size={15} />
                          </Button>
                          <Button
                            variant={user.isActive ? 'icon' : 'primary'}
                            size="sm"
                            disabled={!canToggle || updatingStatus}
                            onClick={() => onToggleUserStatus(user)}
                            aria-label={
                              user.isActive
                                ? `Deactivate ${displayName}`
                                : `Activate ${displayName}`
                            }
                            title={
                              isSelf && user.isActive
                                ? 'You cannot deactivate your own account'
                                : user.isActive
                                  ? 'Deactivate user'
                                  : 'Activate user'
                            }
                            className={
                              user.isActive
                                ? 'hover:enabled:border-danger hover:enabled:text-danger dark:hover:enabled:border-danger-dark dark:hover:enabled:text-danger-dark'
                                : 'h-8 w-8 p-0'
                            }
                          >
                            <Icon name={user.isActive ? 'power' : 'check'} size={15} />
                          </Button>
                        </div>
                      </td>
                    </tr>
                  )
                })}
          </tbody>
        </table>
      </div>
      {footer}
    </div>
  )
}
