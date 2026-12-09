using System.ComponentModel.DataAnnotations;

namespace EventManagement.Application.DTOs.Attendance;

public sealed class CheckOutAttendanceRequest : IValidatableObject
{
    [Required]
    public Guid EventId { get; set; }

    public Guid? RegistrationId { get; set; }

    [StringLength(32)]
    public string? TicketCode { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (EventId == Guid.Empty)
        {
            yield return new ValidationResult("EventId is required.", [nameof(EventId)]);
        }

        var hasRegistrationId = RegistrationId.HasValue && RegistrationId.Value != Guid.Empty;
        var hasTicketCode = !string.IsNullOrWhiteSpace(TicketCode);

        if (!hasRegistrationId && !hasTicketCode)
        {
            yield return new ValidationResult(
                "Either RegistrationId or TicketCode is required.",
                [nameof(RegistrationId), nameof(TicketCode)]);
        }
    }
}
