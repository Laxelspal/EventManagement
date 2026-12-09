import type { UserSummary } from '../../types/api.types'
import { Avatar, Badge, Icon, Modal } from '../ui'

interface UserStatusModalProps {
  user: UserSummary | null
  loading: boolean
  error: string | null
  onClose: () => void
  onConfirm: () => void
}

export function UserStatusModal({
  user,
  loading,
  error,
  onClose,
  onConfirm,
}: UserStatusModalProps) {
  const isDeactivating = Boolean(user?.isActive)

  return (
    <Modal
      open={Boolean(user)}
      title={isDeactivating ? 'Deactivate User' : 'Activate User'}
      onClose={onClose}
      cancelLabel="Cancel"
      submitLabel={isDeactivating ? 'Deactivate' : 'Activate'}
      submitVariant={isDeactivating ? 'danger' : 'primary'}
      submitLoading={loading}
      submitLoadingText={isDeactivating ? 'Deactivating...' : 'Activating...'}
      onSubmit={onConfirm}
    >
      {user && (
        <div className="space-y-4">
          {error && (
            <div
              role="alert"
              className="flex items-start gap-2 rounded-lg border border-danger/30 bg-danger/10 px-3 py-2.5 text-sm text-danger dark:border-danger-dark/30 dark:bg-danger-dark/15 dark:text-danger-dark"
            >
              <Icon name="alert" size={16} className="mt-0.5" />
              <span>{error}</span>
            </div>
          )}

          <div className="flex items-center gap-3 rounded-lg border border-line bg-page p-3 dark:border-line-dark dark:bg-page-dark">
            <Avatar name={user.fullName} email={user.email} />
            <div className="min-w-0 flex-1">
              <div className="truncate font-medium text-ink dark:text-ink-dark">
                {user.fullName}
              </div>
              <div className="truncate text-xs text-muted dark:text-muted-dark">
                {user.email}
              </div>
            </div>
            <Badge tone={user.isActive ? 'success' : 'muted'} dot>
              {user.isActive ? 'Active' : 'Inactive'}
            </Badge>
          </div>

          <p className="m-0 text-sm text-muted dark:text-muted-dark">
            {isDeactivating
              ? 'This user will immediately lose access to their account and will not be able to sign in until reactivated.'
              : 'This user will regain access to their account and be able to sign in immediately.'}
          </p>
        </div>
      )}
    </Modal>
  )
}
