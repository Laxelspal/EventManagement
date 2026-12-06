using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs.Events;

public sealed class EventQueryParameters
{
    public string? Search { get; set; }
    public Guid? CategoryId { get; set; }
    public string? Location { get; set; }
    public DateTime? FromDateUtc { get; set; }
    public DateTime? ToDateUtc { get; set; }
    public EventStatus? Status { get; set; }
    public string? SortBy { get; set; } = "startAt";
    public string? SortDirection { get; set; } = "asc";
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
