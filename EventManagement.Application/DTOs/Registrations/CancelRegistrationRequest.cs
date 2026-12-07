using System.ComponentModel.DataAnnotations;

namespace EventManagement.Application.DTOs.Registrations;

public sealed class CancelRegistrationRequest
{
    [MaxLength(500)]
    public string? Reason { get; set; }
}
