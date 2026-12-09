import { useCallback, useState } from 'react'
import type { UserModalMode } from '../components/users/UserDetailsModal'
import { useApiRequest } from './useApiRequest'
import { useAuth } from './useAuth'
import { usePaginatedQuery } from './usePaginatedQuery'
import { useToast } from './useToast'
import { usersService } from '../services/users.service'
import type {
  UserDetails,
  UserQueryParams,
  UserRole,
  UserSummary,
} from '../types/api.types'

export type UserSortField = 'createdAt' | 'fullName' | 'email' | 'role' | 'isActive'

export function useUserManagement() {
  const { user: currentUser } = useAuth()
  const { showToast } = useToast()

  const [selectedUserId, setSelectedUserId] = useState<string | null>(null)
  const [modalMode, setModalMode] = useState<UserModalMode>('view')
  const [userToToggle, setUserToToggle] = useState<UserSummary | null>(null)

  const fetchUsers = useCallback(
    (query: UserQueryParams, signal: AbortSignal) => usersService.search(query, signal),
    [],
  )

  const {
    items: users,
    totalCount,
    page,
    pageSize,
    totalPages,
    query,
    loading,
    error,
    setSearch,
    setSort,
    setPage,
    setPageSize,
    setFilters,
    refetch,
  } = usePaginatedQuery<UserSummary, UserQueryParams>(fetchUsers, {
    SortBy: 'createdAt',
    IsDescending: true,
    Take: 10,
  })

  const {
    loading: updatingStatus,
    error: statusError,
    execute: updateUserStatus,
    reset: resetStatusUpdate,
  } = useApiRequest<UserDetails, [string, boolean]>((signal, id, isActive) =>
    usersService.updateStatus(id, { isActive }, signal),
  )

  const hasActiveFilters = Boolean(
    query.Search?.trim() || query.Role !== undefined || query.IsActive !== undefined,
  )

  const setRoleFilter = useCallback(
    (role?: UserRole) => {
      setFilters({ Role: role })
    },
    [setFilters],
  )

  const setStatusFilter = useCallback(
    (isActive?: boolean) => {
      setFilters({ IsActive: isActive })
    },
    [setFilters],
  )

  const clearFilters = useCallback(() => {
    setFilters({ Search: '', Role: undefined, IsActive: undefined })
  }, [setFilters])

  const toggleSort = useCallback(
    (field: UserSortField) => {
      if (query.SortBy === field) {
        setSort(field, !query.IsDescending)
      } else {
        setSort(field, false)
      }
    },
    [query.SortBy, query.IsDescending, setSort],
  )

  const openUserModal = useCallback((id: string, mode: UserModalMode) => {
    setSelectedUserId(id)
    setModalMode(mode)
  }, [])

  const closeUserModal = useCallback(() => {
    setSelectedUserId(null)
  }, [])

  const openStatusModal = useCallback(
    (user: UserSummary) => {
      resetStatusUpdate()
      setUserToToggle(user)
    },
    [resetStatusUpdate],
  )

  const closeStatusModal = useCallback(() => {
    if (updatingStatus) return
    resetStatusUpdate()
    setUserToToggle(null)
  }, [updatingStatus, resetStatusUpdate])

  const confirmStatusChange = useCallback(async () => {
    if (!userToToggle?.id || updatingStatus) return

    const nextIsActive = !userToToggle.isActive
    const updated = await updateUserStatus(userToToggle.id, nextIsActive)
    if (updated) {
      showToast(
        nextIsActive ? 'User activated successfully.' : 'User deactivated successfully.',
        'success',
      )
      resetStatusUpdate()
      setUserToToggle(null)
      if (query.IsActive !== undefined && users.length === 1 && page > 1) {
        setPage(page - 1)
      } else {
        refetch()
      }
    }
  }, [
    userToToggle,
    updatingStatus,
    updateUserStatus,
    showToast,
    resetStatusUpdate,
    query.IsActive,
    users.length,
    page,
    setPage,
    refetch,
  ])

  return {
    currentUserId: currentUser?.id ?? null,
    users,
    totalCount,
    page,
    pageSize,
    totalPages,
    search: query.Search ?? '',
    roleFilter: query.Role,
    statusFilter: query.IsActive,
    sortBy: (query.SortBy ?? 'createdAt') as UserSortField,
    isDescending: Boolean(query.IsDescending),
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
    setSort,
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
  }
}
