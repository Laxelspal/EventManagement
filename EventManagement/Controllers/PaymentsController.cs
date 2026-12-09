using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Payments;
using EventManagement.Application.Services;
using EventManagement.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class PaymentsController : ApiControllerBase
{
    private readonly IPaymentService _paymentService;

    public PaymentsController(IPaymentService paymentService)
    {
        _paymentService = paymentService;
    }

    [HttpPost("simulate")]
    public async Task<ActionResult<ApiResponse<PaymentDto>>> Simulate(
        [FromBody] SimulatePaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await _paymentService.SimulateAsync(request, cancellationToken);
        if (result.IsSuccess && result.StatusCode == StatusCodes.Status201Created)
        {
            return FromCreatedResult(result, nameof(GetById), created => new { id = created.Id });
        }

        return FromResult(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<PaymentDto>>> GetById(
        Guid id,
        CancellationToken cancellationToken = default)
        => FromResult(await _paymentService.GetByIdAsync(id, cancellationToken));

    [HttpGet("registrations/{registrationId:guid}")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<PaymentDto>>>> GetByRegistrationId(
        Guid registrationId,
        CancellationToken cancellationToken = default)
        => FromResult(await _paymentService.GetByRegistrationIdAsync(registrationId, cancellationToken));

    [HttpGet("my")]
    public async Task<ActionResult<ApiResponse<PagedResultDto<PaymentDto>>>> GetMyPayments(
        [FromQuery] PaymentQueryParameters query,
        CancellationToken cancellationToken = default)
        => FromResult(await _paymentService.GetMyPaymentsAsync(query, cancellationToken));

    [HttpGet]
    [Authorize(Policy = AuthorizationPolicies.RequireAdmin)]
    public async Task<ActionResult<ApiResponse<PagedResultDto<PaymentDto>>>> Search(
        [FromQuery] PaymentQueryParameters query,
        CancellationToken cancellationToken = default)
        => FromResult(await _paymentService.SearchAsync(query, cancellationToken));
}
