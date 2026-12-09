using AutoMapper;
using EventManagement.Application.Abstractions;
using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Payments;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.Services;

public sealed class PaymentService : IPaymentService
{
    private const string SystemProviderName = "System";
    private const string DefaultRefundReason = "Registration cancelled.";
    private const string PendingCancelledReason = "Registration cancelled before payment completed.";

    private readonly IPaymentRepository _paymentRepository;
    private readonly IRegistrationRepository _registrationRepository;
    private readonly IPaymentSimulator _paymentSimulator;
    private readonly ICurrentUserService _currentUserService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;
    private readonly IMapper _mapper;

    public PaymentService(
        IPaymentRepository paymentRepository,
        IRegistrationRepository registrationRepository,
        IPaymentSimulator paymentSimulator,
        ICurrentUserService currentUserService,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        IMapper mapper)
    {
        _paymentRepository = paymentRepository;
        _registrationRepository = registrationRepository;
        _paymentSimulator = paymentSimulator;
        _currentUserService = currentUserService;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
        _mapper = mapper;
    }

    public async Task<ServiceResult<PaymentDto>> SimulateAsync(
        SimulatePaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_currentUserService.UserId is not Guid currentUserId)
        {
            return ServiceResult<PaymentDto>.Unauthorized("Authentication is required to process payments.");
        }

        if (request.RegistrationId == Guid.Empty)
        {
            return ServiceResult<PaymentDto>.BadRequest("RegistrationId is required.");
        }

        if (!Enum.IsDefined(request.Outcome))
        {
            return ServiceResult<PaymentDto>.BadRequest("Invalid simulated payment outcome.");
        }

        var idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? null
            : request.IdempotencyKey.Trim();

        if (idempotencyKey is not null && idempotencyKey.Length > 100)
        {
            return ServiceResult<PaymentDto>.BadRequest("IdempotencyKey must be 100 characters or fewer.");
        }

        if (!string.IsNullOrWhiteSpace(request.FailureReason) && request.FailureReason.Trim().Length > 500)
        {
            return ServiceResult<PaymentDto>.BadRequest("FailureReason must be 500 characters or fewer.");
        }

        var isAdmin = _currentUserService.IsInRole(nameof(UserRole.Admin));

        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            await _registrationRepository.AcquireRegistrationLockAsync(request.RegistrationId, ct);

            var registration = await _registrationRepository.GetByIdWithEventAsync(request.RegistrationId, ct);
            if (registration is null)
            {
                return ServiceResult<PaymentDto>.NotFound($"Registration '{request.RegistrationId}' was not found.");
            }

            if (registration.UserId != currentUserId && !isAdmin)
            {
                return ServiceResult<PaymentDto>.Forbidden("You do not have permission to pay for this registration.");
            }

            if (idempotencyKey is not null)
            {
                var existing = await _paymentRepository.GetByIdempotencyKeyAsync(registration.Id, idempotencyKey, ct);
                if (existing is not null)
                {
                    return ServiceResult<PaymentDto>.Ok(_mapper.Map<PaymentDto>(existing));
                }
            }

            if (registration.Status == RegistrationStatus.Cancelled)
            {
                return ServiceResult<PaymentDto>.Conflict("Cannot process payment for a cancelled registration.");
            }

            if (registration.Event.Status == EventStatus.Cancelled)
            {
                return ServiceResult<PaymentDto>.Conflict("Cannot process payment for a cancelled event.");
            }

            if (await _paymentRepository.HasSucceededPaymentAsync(registration.Id, ct))
            {
                return ServiceResult<PaymentDto>.Conflict("Registration has already been paid.");
            }

            var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
            var isFreeEvent = registration.UnitPrice == 0m;

            Payment payment;
            if (isFreeEvent)
            {
                var reference = await GenerateUniqueReferenceAsync(utcNow, "FREE", ct);
                payment = new Payment
                {
                    RegistrationId = registration.Id,
                    Amount = 0m,
                    Currency = registration.Event.Currency,
                    Status = PaymentStatus.Succeeded,
                    Method = PaymentMethod.Free,
                    Provider = SystemProviderName,
                    TransactionReference = reference,
                    PaidAtUtc = utcNow,
                    IdempotencyKey = idempotencyKey
                };

                registration.Status = RegistrationStatus.Confirmed;
            }
            else
            {
                if (!request.Method.HasValue || !Enum.IsDefined(request.Method.Value))
                {
                    return ServiceResult<PaymentDto>.BadRequest("A valid payment method is required for paid events.");
                }

                if (request.Method.Value == PaymentMethod.Free)
                {
                    return ServiceResult<PaymentDto>.BadRequest("Payment method 'Free' is not valid for paid events.");
                }

                var simulation = _paymentSimulator.Simulate(new PaymentSimulationInput(
                    request.Method.Value,
                    request.Outcome,
                    request.FailureReason));

                var reference = await GenerateUniqueReferenceAsync(utcNow, "SIM", ct);
                payment = new Payment
                {
                    RegistrationId = registration.Id,
                    Amount = registration.UnitPrice,
                    Currency = registration.Event.Currency,
                    Status = simulation.Succeeded ? PaymentStatus.Succeeded : PaymentStatus.Failed,
                    Method = request.Method.Value,
                    Provider = simulation.Provider,
                    TransactionReference = reference,
                    PaidAtUtc = simulation.Succeeded ? utcNow : null,
                    FailureReason = simulation.Succeeded ? null : simulation.FailureReason,
                    IdempotencyKey = idempotencyKey
                };

                registration.Status = simulation.Succeeded
                    ? RegistrationStatus.Confirmed
                    : RegistrationStatus.Pending;
            }

            await _paymentRepository.AddAsync(payment, ct);
            _registrationRepository.Update(registration);
            await _unitOfWork.SaveChangesAsync(ct);

            var details = await _paymentRepository.GetDetailsByIdAsync(payment.Id, ct);
            return ServiceResult<PaymentDto>.Created(_mapper.Map<PaymentDto>(details!));
        }, cancellationToken);
    }

    public async Task<ServiceResult<PaymentDto>> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        if (_currentUserService.UserId is not Guid currentUserId)
        {
            return ServiceResult<PaymentDto>.Unauthorized("Authentication is required.");
        }

        var payment = await _paymentRepository.GetDetailsByIdAsync(id, cancellationToken);
        if (payment is null)
        {
            return ServiceResult<PaymentDto>.NotFound($"Payment '{id}' was not found.");
        }

        if (!CanAccessRegistrationPayments(currentUserId, payment.Registration.UserId, payment.Registration.Event.OrganizerId))
        {
            return ServiceResult<PaymentDto>.Forbidden("You do not have permission to view this payment.");
        }

        return ServiceResult<PaymentDto>.Ok(_mapper.Map<PaymentDto>(payment));
    }

    public async Task<ServiceResult<IReadOnlyList<PaymentDto>>> GetByRegistrationIdAsync(
        Guid registrationId,
        CancellationToken cancellationToken = default)
    {
        if (_currentUserService.UserId is not Guid currentUserId)
        {
            return ServiceResult<IReadOnlyList<PaymentDto>>.Unauthorized("Authentication is required.");
        }

        var registration = await _registrationRepository.GetByIdWithEventAsync(registrationId, cancellationToken);
        if (registration is null)
        {
            return ServiceResult<IReadOnlyList<PaymentDto>>.NotFound($"Registration '{registrationId}' was not found.");
        }

        if (!CanAccessRegistrationPayments(currentUserId, registration.UserId, registration.Event.OrganizerId))
        {
            return ServiceResult<IReadOnlyList<PaymentDto>>.Forbidden(
                "You do not have permission to view payment history for this registration.");
        }

        var history = await _paymentRepository.GetHistoryByRegistrationIdAsync(registrationId, cancellationToken);
        return ServiceResult<IReadOnlyList<PaymentDto>>.Ok(_mapper.Map<IReadOnlyList<PaymentDto>>(history));
    }

    public async Task<ServiceResult<PagedResultDto<PaymentDto>>> GetMyPaymentsAsync(
        PaymentQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        if (_currentUserService.UserId is not Guid currentUserId)
        {
            return ServiceResult<PagedResultDto<PaymentDto>>.Unauthorized("Authentication is required.");
        }

        var normalized = NormalizeQuery(query);
        var paged = await _paymentRepository.SearchAsync(
            normalized,
            new PaymentScope(UserId: currentUserId),
            cancellationToken);

        return ServiceResult<PagedResultDto<PaymentDto>>.Ok(_mapper.Map<PagedResultDto<PaymentDto>>(paged));
    }

    public async Task<ServiceResult<PagedResultDto<PaymentDto>>> SearchAsync(
        PaymentQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        if (_currentUserService.UserId is null)
        {
            return ServiceResult<PagedResultDto<PaymentDto>>.Unauthorized("Authentication is required.");
        }

        var normalized = NormalizeQuery(query);
        var paged = await _paymentRepository.SearchAsync(
            normalized,
            new PaymentScope(),
            cancellationToken);

        return ServiceResult<PagedResultDto<PaymentDto>>.Ok(_mapper.Map<PagedResultDto<PaymentDto>>(paged));
    }

    public async Task RefundRegistrationPaymentsAsync(
        Registration registration,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        var payments = await _paymentRepository.GetByRegistrationIdAsync(registration.Id, cancellationToken);
        if (payments.Count == 0)
        {
            return;
        }

        var refundReason = string.IsNullOrWhiteSpace(registration.CancellationReason)
            ? DefaultRefundReason
            : registration.CancellationReason.Trim();

        foreach (var payment in payments)
        {
            if (payment.Status == PaymentStatus.Succeeded && payment.Amount > 0m)
            {
                payment.Status = PaymentStatus.Refunded;
                payment.RefundedAtUtc = utcNow;
                payment.RefundReason = refundReason;
                _paymentRepository.Update(payment);
            }
            else if (payment.Status == PaymentStatus.Pending)
            {
                payment.Status = PaymentStatus.Failed;
                payment.FailureReason = PendingCancelledReason;
                _paymentRepository.Update(payment);
            }
        }
    }

    private bool CanAccessRegistrationPayments(Guid currentUserId, Guid registrationUserId, Guid eventOrganizerId)
    {
        if (registrationUserId == currentUserId)
        {
            return true;
        }

        if (_currentUserService.IsInRole(nameof(UserRole.Admin)))
        {
            return true;
        }

        return _currentUserService.IsInRole(nameof(UserRole.Organizer)) &&
               eventOrganizerId == currentUserId;
    }

    private async Task<string> GenerateUniqueReferenceAsync(
        DateTime utcNow,
        string prefix,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var reference = _paymentSimulator.GenerateTransactionReference(utcNow, prefix);
            if (!await _paymentRepository.ExistsByTransactionReferenceAsync(reference, cancellationToken))
            {
                return reference;
            }
        }

        return $"{prefix}-{utcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..28].ToUpperInvariant();
    }

    private static PaymentQueryParameters NormalizeQuery(PaymentQueryParameters query)
    {
        var hasExplicitSort = !string.IsNullOrWhiteSpace(query.SortBy);

        return new PaymentQueryParameters
        {
            Search = query.GetNormalizedSearch(),
            RegistrationId = query.RegistrationId,
            EventId = query.EventId,
            Status = query.Status,
            Method = query.Method,
            FromDateUtc = query.FromDateUtc,
            ToDateUtc = query.ToDateUtc,
            SortBy = query.GetNormalizedSortBy("createdAt"),
            IsDescending = hasExplicitSort ? query.IsDescending : true,
            Skip = query.GetNormalizedSkip(),
            Take = query.GetNormalizedTake()
        };
    }
}
