using System.Linq.Expressions;
using EventManagement.Application.DTOs.Common;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Persistence.Extensions;

public static class QueryableExtensions
{
    public const string LikeEscapeChar = "\\";

    public static string ToLikePattern(string input)
        => $"%{input
            .Replace("\\", "\\\\")
            .Replace("%", "\\%")
            .Replace("_", "\\_")
            .Replace("[", "\\[")}%";

    public static IQueryable<T> ApplySearch<T>(
        this IQueryable<T> query,
        string? search,
        Func<string, Expression<Func<T, bool>>> predicateFactory)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return query;
        }

        var pattern = ToLikePattern(search.Trim());
        return query.Where(predicateFactory(pattern));
    }

    public static IOrderedQueryable<T> ApplySorting<T>(
        this IQueryable<T> query,
        string? sortBy,
        bool isDescending,
        IReadOnlyDictionary<string, Func<IQueryable<T>, bool, IOrderedQueryable<T>>> sortMap,
        Func<IQueryable<T>, bool, IOrderedQueryable<T>> defaultSort)
    {
        if (!string.IsNullOrWhiteSpace(sortBy) && sortMap.TryGetValue(sortBy.Trim(), out var sorter))
        {
            return sorter(query, isDescending);
        }

        return defaultSort(query, isDescending);
    }

    public static async Task<PagedResultDto<TDto>> ToPagedResultAsync<TEntity, TDto>(
        this IQueryable<TEntity> query,
        PaginationDto pagination,
        Expression<Func<TEntity, TDto>> selector,
        CancellationToken cancellationToken = default)
    {
        var totalCount = await query.LongCountAsync(cancellationToken);

        var items = await query
            .Skip(pagination.GetNormalizedSkip())
            .Take(pagination.GetNormalizedTake())
            .Select(selector)
            .ToListAsync(cancellationToken);

        return new PagedResultDto<TDto>
        {
            TotalCount = totalCount,
            Items = items
        };
    }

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
