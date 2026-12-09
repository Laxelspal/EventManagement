using EventManagement.Application.Abstractions;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Users;
using EventManagement.Domain.Entities;
using EventManagement.Infrastructure.Persistence.Extensions;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Persistence.Repositories;

public sealed class UserRepository : EfRepository<User>, IUserRepository
{
    private static readonly IReadOnlyDictionary<string, Func<IQueryable<User>, bool, IOrderedQueryable<User>>> SortMap =
        new Dictionary<string, Func<IQueryable<User>, bool, IOrderedQueryable<User>>>(StringComparer.OrdinalIgnoreCase)
        {
            ["fullname"] = (q, desc) => desc
                ? q.OrderByDescending(u => u.FullName).ThenBy(u => u.Email)
                : q.OrderBy(u => u.FullName).ThenBy(u => u.Email),
            ["email"] = (q, desc) => desc
                ? q.OrderByDescending(u => u.Email)
                : q.OrderBy(u => u.Email),
            ["role"] = (q, desc) => desc
                ? q.OrderByDescending(u => u.Role).ThenBy(u => u.FullName)
                : q.OrderBy(u => u.Role).ThenBy(u => u.FullName),
            ["isactive"] = (q, desc) => desc
                ? q.OrderByDescending(u => u.IsActive).ThenBy(u => u.FullName)
                : q.OrderBy(u => u.IsActive).ThenBy(u => u.FullName),
            ["createdat"] = (q, desc) => desc
                ? q.OrderByDescending(u => u.CreatedAt).ThenBy(u => u.FullName)
                : q.OrderBy(u => u.CreatedAt).ThenBy(u => u.FullName)
        };

    private static readonly Func<IQueryable<User>, bool, IOrderedQueryable<User>> DefaultSort =
        (q, desc) => desc
            ? q.OrderByDescending(u => u.CreatedAt).ThenBy(u => u.FullName)
            : q.OrderBy(u => u.CreatedAt).ThenBy(u => u.FullName);

    public UserRepository(AppDbContext dbContext) : base(dbContext)
    {
    }

    public Task<PagedResultDto<UserSummaryDto>> SearchAsync(
        UserQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var usersQuery = DbSet.AsNoTracking()
            .ApplySearch(
                query.Search,
                pattern => u =>
                    EF.Functions.Like(u.FullName, pattern, QueryableExtensions.LikeEscapeChar) ||
                    EF.Functions.Like(u.Email, pattern, QueryableExtensions.LikeEscapeChar));

        if (query.Role.HasValue)
        {
            usersQuery = usersQuery.Where(u => u.Role == query.Role.Value);
        }

        if (query.IsActive.HasValue)
        {
            usersQuery = usersQuery.Where(u => u.IsActive == query.IsActive.Value);
        }

        var orderedQuery = usersQuery.ApplySorting(
            query.SortBy,
            query.IsDescending,
            SortMap,
            DefaultSort);

        return orderedQuery.ToPagedResultAsync(
            query,
            u => new UserSummaryDto
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email,
                PhoneNumber = u.PhoneNumber,
                Role = u.Role,
                IsActive = u.IsActive,
                CreatedAt = u.CreatedAt
            },
            cancellationToken);
    }

    public Task<UserDetailsDto?> GetDetailsByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return DbSet.AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new UserDetailsDto
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email,
                PhoneNumber = u.PhoneNumber,
                Role = u.Role,
                IsActive = u.IsActive,
                CreatedAt = u.CreatedAt,
                LastModifiedAt = u.LastModifiedAt,
                OrganizedEventsCount = u.OrganizedEvents.Count,
                RegistrationsCount = u.Registrations.Count
            })
            .FirstOrDefaultAsync(cancellationToken);
    }
}
