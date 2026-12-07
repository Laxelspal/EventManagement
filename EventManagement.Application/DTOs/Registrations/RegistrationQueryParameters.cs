using EventManagement.Application.DTOs.Common;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs.Registrations;

public sealed class RegistrationQueryParameters : PaginationDto
{
    public RegistrationStatus? Status { get; set; }
    public Guid? EventId { get; set; }
    public DateTime? FromDateUtc { get; set; }
    public DateTime? ToDateUtc { get; set; }
}
