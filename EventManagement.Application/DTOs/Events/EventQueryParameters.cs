using EventManagement.Application.DTOs.Common;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs.Events;

public sealed class EventQueryParameters : PaginationDto
{
    public Guid? CategoryId { get; set; }
    public string? Location { get; set; }
    public DateTime? FromDateUtc { get; set; }
    public DateTime? ToDateUtc { get; set; }
    public EventStatus? Status { get; set; }
}
