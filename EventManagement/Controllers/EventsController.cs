using EventManagement.Application.Abstractions;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Events;
using EventManagement.Application.Services;
using EventManagement.Authorization;
using Microsoft.AspNetCore.Authorization;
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
    [Authorize(Policy = AuthorizationPolicies.RequireEventManager)]
    public async Task<ActionResult<ApiResponse<EventDetailsDto>>> Create(
        [FromBody] CreateEventRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await _eventService.CreateAsync(request, cancellationToken);
        return FromCreatedResult(result, nameof(GetById), created => new { id = created.Id });
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = AuthorizationPolicies.RequireEventManager)]
    public async Task<ActionResult<ApiResponse<EventDetailsDto>>> Update(
        Guid id,
        [FromBody] UpdateEventRequest request,
        CancellationToken cancellationToken = default)
        => FromResult(await _eventService.UpdateAsync(id, request, cancellationToken));

    [HttpPatch("{id:guid}/status")]
    [Authorize(Policy = AuthorizationPolicies.RequireEventManager)]
    public async Task<ActionResult<ApiResponse<EventDetailsDto>>> UpdateStatus(
        Guid id,
        [FromBody] UpdateEventStatusRequest request,
        CancellationToken cancellationToken = default)
        => FromResult(await _eventService.UpdateStatusAsync(id, request, cancellationToken));

    [HttpPatch("{id:guid}/cancel")]
    [Authorize(Policy = AuthorizationPolicies.RequireEventManager)]
    public async Task<ActionResult<ApiResponse<object>>> Cancel(
        Guid id,
        CancellationToken cancellationToken = default)
        => FromResult(await _eventService.CancelAsync(id, cancellationToken));

    [HttpPost("{id:guid}/image")]
    [Authorize(Policy = AuthorizationPolicies.RequireEventManager)]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<ActionResult<ApiResponse<EventDetailsDto>>> UploadImage(
        Guid id,
        IFormFile? file,
        CancellationToken cancellationToken = default)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(ApiResponse<EventDetailsDto>.Fail("An image file is required."));
        }

        await using var stream = file.OpenReadStream();
        var upload = new EventImageUpload(stream, file.FileName, file.ContentType, file.Length);
        return FromResult(await _eventService.UploadImageAsync(id, upload, cancellationToken));
    }

    [HttpDelete("{id:guid}/image")]
    [Authorize(Policy = AuthorizationPolicies.RequireEventManager)]
    public async Task<ActionResult<ApiResponse<EventDetailsDto>>> DeleteImage(
        Guid id,
        CancellationToken cancellationToken = default)
        => FromResult(await _eventService.DeleteImageAsync(id, cancellationToken));

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = AuthorizationPolicies.RequireEventManager)]
    public async Task<ActionResult<ApiResponse<object>>> Delete(
        Guid id,
        CancellationToken cancellationToken = default)
        => FromResult(await _eventService.DeleteAsync(id, cancellationToken));
}
