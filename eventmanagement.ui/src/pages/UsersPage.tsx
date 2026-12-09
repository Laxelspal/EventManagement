import { Button, Icon, Pagination } from '../components/ui'
import { UserDetailsModal } from '../components/users/UserDetailsModal'
import { UserFiltersBar } from '../components/users/UserFiltersBar'
import { UserManagementHeader } from '../components/users/UserManagementHeader'
import { UsersTable } from '../components/users/UsersTable'
import { UserStatusModal } from '../components/users/UserStatusModal'
import { useUserManagement } from '../hooks/useUserManagement'

export function UsersPage() {
  const {
    currentUserId,
    users,
    totalCount,
    page,
    pageSize,
    totalPages,
    search,
    roleFilter,
    statusFilter,
    sortBy,
    isDescending,
    loading,
    error,
    hasActiveFilters,
    selectedUserId,
    modalMode,
    userToToggle,
    updatingStatus,
    statusError,
    setSearch,
    setRoleFilter,
    setStatusFilter,
    toggleSort,
    setPage,
    setPageSize,
    clearFilters,
    refetch,
    setModalMode,
    openUserModal,
    closeUserModal,
    openStatusModal,
    closeStatusModal,
    confirmStatusChange,
  } = useUserManagement()

  return (
    <section className="space-y-6 rounded-2xl bg-page p-1 text-ink dark:bg-page-dark dark:text-ink-dark">
      <UserManagementHeader totalCount={totalCount} loading={loading} />

      <UserFiltersBar
        search={search}
        roleFilter={roleFilter}
        statusFilter={statusFilter}
        hasActiveFilters={hasActiveFilters}
        onSearch={setSearch}
        onRoleChange={setRoleFilter}
        onStatusChange={setStatusFilter}
        onClearFilters={clearFilters}
      />

      {error && (
        <div
          role="alert"
          className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-danger/30 bg-surface px-4 py-3 text-sm text-danger shadow-xs dark:border-danger-dark/30 dark:bg-surface-dark dark:text-danger-dark"
        >
          <div className="flex items-center gap-2">
            <Icon name="alert" size={16} />
            <span>{error}</span>
          </div>
          <Button variant="ghost" size="sm" onClick={refetch}>
            <Icon name="refresh" size={14} />
            <span>Retry</span>
          </Button>
        </div>
      )}

      <UsersTable
        users={users}
        currentUserId={currentUserId}
        loading={loading}
        updatingStatus={updatingStatus}
        sortBy={sortBy}
        isDescending={isDescending}
        hasActiveFilters={hasActiveFilters}
        onToggleSort={toggleSort}
        onViewUser={(id) => openUserModal(id, 'view')}
        onEditUser={(id) => openUserModal(id, 'edit')}
        onToggleUserStatus={openStatusModal}
        onClearFilters={clearFilters}
        footer={
          !loading && totalCount > 0 ? (
            <Pagination
              embedded
              page={page}
              totalPages={totalPages}
              pageSize={pageSize}
              onPageChange={setPage}
              onPageSizeChange={setPageSize}
            />
          ) : undefined
        }
      />

      <UserDetailsModal
        open={Boolean(selectedUserId)}
        userId={selectedUserId}
        mode={modalMode}
        onModeChange={setModalMode}
        onClose={closeUserModal}
        onSaved={() => refetch()}
      />

      <UserStatusModal
        user={userToToggle}
        loading={updatingStatus}
        error={statusError}
        onClose={closeStatusModal}
        onConfirm={() => void confirmStatusChange()}
      />
    </section>
  )
}
