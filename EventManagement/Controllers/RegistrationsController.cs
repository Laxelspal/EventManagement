using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Registrations;
using EventManagement.Application.Services;
using EventManagement.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class RegistrationsController : ApiControllerBase
{
    private readonly IRegistrationService _registrationService;

    public RegistrationsController(IRegistrationService registrationService)
    {
        _registrationService = registrationService;
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<RegistrationDto>>> Create(
        [FromBody] CreateRegistrationRequest request,
        CancellationToken cancellationToken = default)
        => FromResult(await _registrationService.CreateAsync(request, cancellationToken));

    [HttpGet("my")]
    public async Task<ActionResult<ApiResponse<PagedResultDto<RegistrationDto>>>> GetMyRegistrations(
        [FromQuery] RegistrationQueryParameters query,
        CancellationToken cancellationToken = default)
        => FromResult(await _registrationService.GetMyRegistrationsAsync(query, cancellationToken));

    [HttpGet("/api/events/{id:guid}/registrations")]
    [Authorize(Policy = AuthorizationPolicies.RequireEventManager)]
    public async Task<ActionResult<ApiResponse<PagedResultDto<RegistrationDto>>>> GetEventRegistrations(
        Guid id,
        [FromQuery] RegistrationQueryParameters query,
        CancellationToken cancellationToken = default)
        => FromResult(await _registrationService.GetEventRegistrationsAsync(id, query, cancellationToken));

    [HttpPatch("{id:guid}/cancel")]
    public async Task<ActionResult<ApiResponse<RegistrationDto>>> Cancel(
        Guid id,
        [FromBody] CancelRegistrationRequest? request = null,
        CancellationToken cancellationToken = default)
        => FromResult(await _registrationService.CancelAsync(id, request, cancellationToken));
}
