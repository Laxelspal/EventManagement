using System.Linq.Expressions;
using EventManagement.Application.DTOs.Common;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Persistence.Extensions;

public static class QueryableExtensions
{
    public static IQueryable<T> WhereIf<T>(
        this IQueryable<T> query,
        bool condition,
        Expression<Func<T, bool>> predicate)
        => condition ? query.Where(predicate) : query;

    public static async Task<PagedResultDto<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query,
        PaginationDto pagination,
        CancellationToken cancellationToken = default)
    {
        var totalCount = await query.LongCountAsync(cancellationToken);

        var items = await query
            .Skip(pagination.GetNormalizedSkip())
            .Take(pagination.GetNormalizedTake())
            .ToListAsync(cancellationToken);

        return new PagedResultDto<T>
        {
            TotalCount = totalCount,
            Items = items
        };
    }
}
