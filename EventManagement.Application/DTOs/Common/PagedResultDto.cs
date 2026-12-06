namespace EventManagement.Application.DTOs.Common;

public sealed class PagedResultDto<T>
{
    public long TotalCount { get; init; }
    public List<T> Items { get; init; } = [];
}
