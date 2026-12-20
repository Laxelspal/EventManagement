using EventManagement.Application.Abstractions;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Users;
using EventManagement.Domain.Entities;
using EventManagement.Infrastructure.Persistence.Extensions;
using Microsoft.EntityFrameworkCore;
using System.Linq.Dynamic.Core;

namespace EventManagement.Infrastructure.Persistence.Repositories;

public sealed class UserRepository : EfRepository<User>, IUserRepository
{
    public UserRepository(AppDbContext dbContext) : base(dbContext)
    {
    }

    public Task<PagedResultDto<User>> SearchAsync(
        UserQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var search = query.GetNormalizedSearch();

        var usersQuery = DbSet.AsNoTracking()
            .WhereIf(
                search is not null,
                u => u.FullName.Contains(search!) || u.Email.Contains(search!))
            .WhereIf(query.Role.HasValue, u => u.Role == query.Role!.Value)
            .WhereIf(query.IsActive.HasValue, u => u.IsActive == query.IsActive!.Value)
            .OrderBy(string.IsNullOrWhiteSpace(query.SortBy) ? "CreatedAt asc, FullName asc" : query.SortBy);

        return usersQuery.ToPagedResultAsync(query, cancellationToken);
    }

    public Task<User?> GetDetailsByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return DbSet.AsNoTracking()
            .AsSplitQuery()
            .Include(u => u.OrganizedEvents)
            .Include(u => u.Registrations)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
    }
}
