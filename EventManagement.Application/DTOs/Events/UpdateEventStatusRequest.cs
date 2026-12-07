using System.ComponentModel.DataAnnotations;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs.Events;

public sealed class UpdateEventStatusRequest
{
    [Required]
    public EventStatus Status { get; set; }
}
