using System.ComponentModel.DataAnnotations;

namespace EventManagement.Application.DTOs.Registrations;

public sealed class CreateRegistrationRequest
{
    [Required]
    public Guid EventId { get; set; }
}
