using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Events;
using EventManagement.Application.Services;
using EventManagement.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class EventsController : ApiControllerBase
{
    private const string EventManagersRoles = $"{nameof(UserRole.Admin)},{nameof(UserRole.Organizer)}";
    private readonly IEventService _eventService;

    public EventsController(IEventService eventService)
    {
        _eventService = eventService;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<PagedResultDto<EventListItemDto>>>> Search(
        [FromQuery] EventQueryParameters query,
        CancellationToken cancellationToken = default)
        => FromResult(await _eventService.SearchAsync(query, cancellationToken));

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<EventDetailsDto>>> GetById(
        Guid id,
        CancellationToken cancellationToken = default)
        => FromResult(await _eventService.GetByIdAsync(id, cancellationToken));

    [HttpPost]
    [Authorize(Roles = EventManagersRoles)]
    public async Task<ActionResult<ApiResponse<EventDetailsDto>>> Create(
        [FromBody] CreateEventRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await _eventService.CreateAsync(request, cancellationToken);
        return FromCreatedResult(result, nameof(GetById), created => new { id = created.Id });
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = EventManagersRoles)]
    public async Task<ActionResult<ApiResponse<EventDetailsDto>>> Update(
        Guid id,
        [FromBody] UpdateEventRequest request,
        CancellationToken cancellationToken = default)
        => FromResult(await _eventService.UpdateAsync(id, request, cancellationToken));

    [HttpPatch("{id:guid}/cancel")]
    [Authorize(Roles = EventManagersRoles)]
    public async Task<ActionResult<ApiResponse<object>>> Cancel(
        Guid id,
        CancellationToken cancellationToken = default)
        => FromResult(await _eventService.CancelAsync(id, cancellationToken));

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = EventManagersRoles)]
    public async Task<ActionResult<ApiResponse<object>>> Delete(
        Guid id,
        CancellationToken cancellationToken = default)
        => FromResult(await _eventService.DeleteAsync(id, cancellationToken));
}
