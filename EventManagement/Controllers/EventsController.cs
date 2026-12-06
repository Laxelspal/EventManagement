using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Events;
using EventManagement.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class EventsController : ApiControllerBase
{
    private readonly IEventService _eventService;

    public EventsController(IEventService eventService)
    {
        _eventService = eventService;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResultDto<EventListItemDto>>>> Search(
        [FromQuery] EventQueryParameters query,
        CancellationToken cancellationToken = default)
        => FromResult(await _eventService.SearchAsync(query, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<EventDetailsDto>>> GetById(
        Guid id,
        CancellationToken cancellationToken = default)
        => FromResult(await _eventService.GetByIdAsync(id, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<ApiResponse<EventDetailsDto>>> Create(
        [FromBody] CreateEventRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await _eventService.CreateAsync(request, cancellationToken);
        return FromCreatedResult(result, nameof(GetById), created => new { id = created.Id });
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<EventDetailsDto>>> Update(
        Guid id,
        [FromBody] UpdateEventRequest request,
        CancellationToken cancellationToken = default)
        => FromResult(await _eventService.UpdateAsync(id, request, cancellationToken));

    [HttpPatch("{id:guid}/cancel")]
    public async Task<ActionResult<ApiResponse<object>>> Cancel(
        Guid id,
        CancellationToken cancellationToken = default)
        => FromResult(await _eventService.CancelAsync(id, cancellationToken));

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> Delete(
        Guid id,
        CancellationToken cancellationToken = default)
        => FromResult(await _eventService.DeleteAsync(id, cancellationToken));
}
