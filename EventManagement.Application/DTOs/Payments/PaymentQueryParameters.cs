using EventManagement.Application.DTOs.Common;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs.Payments;

public sealed class PaymentQueryParameters : PaginationDto
{
    public Guid? RegistrationId { get; set; }
    public Guid? EventId { get; set; }
    public PaymentStatus? Status { get; set; }
    public PaymentMethod? Method { get; set; }
    public DateTime? FromDateUtc { get; set; }
    public DateTime? ToDateUtc { get; set; }
}
