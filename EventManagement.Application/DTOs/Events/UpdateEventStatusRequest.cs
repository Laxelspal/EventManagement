using EventManagement.Domain.Enums;
using System.ComponentModel.DataAnnotations;

namespace EventManagement.Application.DTOs.Events;

public sealed class UpdateEventStatusRequest
{
    [Required]
    public EventStatus Status { get; set; }
}
