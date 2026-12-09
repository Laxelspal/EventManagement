import { Badge, Icon } from '../ui'

interface UserManagementHeaderProps {
  totalCount: number
  loading: boolean
}

export function UserManagementHeader({
  totalCount,
  loading,
}: UserManagementHeaderProps) {
  return (
    <div className="flex flex-wrap items-start justify-between gap-4">
      <div className="space-y-1">
        <div className="flex flex-wrap items-center gap-2.5">
          <h1 className="m-0 text-2xl font-semibold tracking-tight text-ink dark:text-ink-dark">
            User Management
          </h1>
          {!loading && (
            <Badge tone="neutral" className="gap-1.5">
              <Icon name="users" size={13} />
              <span>
                {totalCount} {totalCount === 1 ? 'user' : 'users'}
              </span>
            </Badge>
          )}
        </div>
        <p className="m-0 text-sm text-muted dark:text-muted-dark">
          Search accounts, manage roles and profile details, and control access status.
        </p>
      </div>
    </div>
  )
}
