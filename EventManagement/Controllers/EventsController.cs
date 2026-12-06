using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Events;
using EventManagement.Application.Services;
using EventManagement.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class EventsController : ControllerBase
{
    private const string EventManagersRoles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Organizer)}";
    private readonly IEventService _eventService;

    public EventsController(IEventService eventService)
    {
        _eventService = eventService;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<PagedResult<EventListItemDto>>> Search(
        [FromQuery] EventQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        var result = await _eventService.SearchAsync(query, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    public async Task<ActionResult<EventDetailsDto>> GetById(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var details = await _eventService.GetByIdAsync(id, cancellationToken);
        return Ok(details);
    }

    [HttpPost]
    [Authorize(Roles = EventManagersRoles)]
    public async Task<ActionResult<EventDetailsDto>> Create(
        [FromBody] CreateEventRequest request,
        CancellationToken cancellationToken = default)
    {
        var created = await _eventService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = EventManagersRoles)]
    public async Task<ActionResult<EventDetailsDto>> Update(
        Guid id,
        [FromBody] UpdateEventRequest request,
        CancellationToken cancellationToken = default)
    {
        var updated = await _eventService.UpdateAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [HttpPatch("{id:guid}/cancel")]
    [Authorize(Roles = EventManagersRoles)]
    public async Task<IActionResult> Cancel(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        await _eventService.CancelAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = EventManagersRoles)]
    public async Task<IActionResult> Delete(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        await _eventService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
