using System.Linq.Expressions;
using EventManagement.Application.Abstractions;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Payments;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Persistence.Extensions;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Persistence.Repositories;

public sealed class PaymentRepository : EfRepository<Payment>, IPaymentRepository
{
    private static readonly Expression<Func<Payment, PaymentDto>> ToDto = p => new PaymentDto
    {
        Id = p.Id,
        RegistrationId = p.RegistrationId,
        TicketCode = p.Registration.TicketCode,
        EventId = p.Registration.EventId,
        EventTitle = p.Registration.Event.Title,
        UserId = p.Registration.UserId,
        AttendeeFullName = p.Registration.User.FullName,
        AttendeeEmail = p.Registration.User.Email,
        Amount = p.Amount,
        Currency = p.Currency,
        Status = p.Status,
        Method = p.Method,
        Provider = p.Provider,
        TransactionReference = p.TransactionReference,
        PaidAtUtc = p.PaidAtUtc,
        FailureReason = p.FailureReason,
        RefundedAtUtc = p.RefundedAtUtc,
        RefundReason = p.RefundReason,
        CreatedAt = p.CreatedAt,
        RegistrationStatus = p.Registration.Status
    };

    private static readonly IReadOnlyDictionary<string, Func<IQueryable<Payment>, bool, IOrderedQueryable<Payment>>> SortMap =
        new Dictionary<string, Func<IQueryable<Payment>, bool, IOrderedQueryable<Payment>>>(StringComparer.OrdinalIgnoreCase)
        {
            ["amount"] = (q, desc) => desc
                ? q.OrderByDescending(p => (double)p.Amount).ThenByDescending(p => p.CreatedAt)
                : q.OrderBy(p => (double)p.Amount).ThenBy(p => p.CreatedAt),
            ["status"] = (q, desc) => desc
                ? q.OrderByDescending(p => p.Status).ThenByDescending(p => p.CreatedAt)
                : q.OrderBy(p => p.Status).ThenBy(p => p.CreatedAt),
            ["method"] = (q, desc) => desc
                ? q.OrderByDescending(p => p.Method).ThenByDescending(p => p.CreatedAt)
                : q.OrderBy(p => p.Method).ThenBy(p => p.CreatedAt),
            ["paidat"] = (q, desc) => desc
                ? q.OrderByDescending(p => p.PaidAtUtc).ThenByDescending(p => p.CreatedAt)
                : q.OrderBy(p => p.PaidAtUtc).ThenBy(p => p.CreatedAt)
        };

    private static readonly Func<IQueryable<Payment>, bool, IOrderedQueryable<Payment>> DefaultSort =
        (q, desc) => desc
            ? q.OrderByDescending(p => p.CreatedAt)
            : q.OrderBy(p => p.CreatedAt);

    public PaymentRepository(AppDbContext dbContext) : base(dbContext)
    {
    }

    public Task<PaymentDto?> GetByIdempotencyKeyAsync(
        Guid registrationId,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
        => DbSet.AsNoTracking()
            .Where(p => p.RegistrationId == registrationId && p.IdempotencyKey == idempotencyKey)
            .Select(ToDto)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<bool> HasSucceededPaymentAsync(
        Guid registrationId,
        CancellationToken cancellationToken = default)
        => DbSet.AsNoTracking()
            .AnyAsync(p => p.RegistrationId == registrationId && p.Status == PaymentStatus.Succeeded, cancellationToken);

    public Task<bool> ExistsByTransactionReferenceAsync(
        string transactionReference,
        CancellationToken cancellationToken = default)
        => DbSet.AsNoTracking()
            .AnyAsync(p => p.TransactionReference == transactionReference, cancellationToken);

    public async Task<IReadOnlyList<Payment>> GetByRegistrationIdAsync(
        Guid registrationId,
        CancellationToken cancellationToken = default)
        => await DbSet
            .Where(p => p.RegistrationId == registrationId)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PaymentDto>> GetHistoryByRegistrationIdAsync(
        Guid registrationId,
        CancellationToken cancellationToken = default)
        => await DbSet.AsNoTracking()
            .Where(p => p.RegistrationId == registrationId)
            .OrderByDescending(p => p.CreatedAt)
            .Select(ToDto)
            .ToListAsync(cancellationToken);

    public Task<PaymentDto?> GetDetailsByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
        => DbSet.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(ToDto)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<PaymentAccessRecord?> GetAccessRecordByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var record = await DbSet.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new
            {
                OrganizerId = p.Registration.Event.OrganizerId,
                Payment = new PaymentDto
                {
                    Id = p.Id,
                    RegistrationId = p.RegistrationId,
                    TicketCode = p.Registration.TicketCode,
                    EventId = p.Registration.EventId,
                    EventTitle = p.Registration.Event.Title,
                    UserId = p.Registration.UserId,
                    AttendeeFullName = p.Registration.User.FullName,
                    AttendeeEmail = p.Registration.User.Email,
                    Amount = p.Amount,
                    Currency = p.Currency,
                    Status = p.Status,
                    Method = p.Method,
                    Provider = p.Provider,
                    TransactionReference = p.TransactionReference,
                    PaidAtUtc = p.PaidAtUtc,
                    FailureReason = p.FailureReason,
                    RefundedAtUtc = p.RefundedAtUtc,
                    RefundReason = p.RefundReason,
                    CreatedAt = p.CreatedAt,
                    RegistrationStatus = p.Registration.Status
                }
            })
            .FirstOrDefaultAsync(cancellationToken);

        return record is null ? null : new PaymentAccessRecord(record.Payment, record.OrganizerId);
    }

    public Task<PagedResultDto<PaymentDto>> SearchAsync(
        PaymentQueryParameters query,
        PaymentScope scope,
        CancellationToken cancellationToken = default)
    {
        var payments = DbSet.AsNoTracking();

        if (scope.UserId.HasValue)
        {
            payments = payments.Where(p => p.Registration.UserId == scope.UserId.Value);
        }

        if (query.RegistrationId.HasValue)
        {
            payments = payments.Where(p => p.RegistrationId == query.RegistrationId.Value);
        }

        if (query.EventId.HasValue)
        {
            payments = payments.Where(p => p.Registration.EventId == query.EventId.Value);
        }

        if (query.Status.HasValue)
        {
            payments = payments.Where(p => p.Status == query.Status.Value);
        }

        if (query.Method.HasValue)
        {
            payments = payments.Where(p => p.Method == query.Method.Value);
        }

        if (query.FromDateUtc.HasValue)
        {
            payments = payments.Where(p => p.CreatedAt >= query.FromDateUtc.Value);
        }

        if (query.ToDateUtc.HasValue)
        {
            payments = payments.Where(p => p.CreatedAt <= query.ToDateUtc.Value);
        }

        payments = payments.ApplySearch(
            query.Search,
            pattern => p =>
                (p.TransactionReference != null && EF.Functions.Like(p.TransactionReference, pattern, QueryableExtensions.LikeEscapeChar)) ||
                EF.Functions.Like(p.Registration.TicketCode, pattern, QueryableExtensions.LikeEscapeChar) ||
                EF.Functions.Like(p.Registration.Event.Title, pattern, QueryableExtensions.LikeEscapeChar) ||
                EF.Functions.Like(p.Registration.User.FullName, pattern, QueryableExtensions.LikeEscapeChar) ||
                EF.Functions.Like(p.Registration.User.Email, pattern, QueryableExtensions.LikeEscapeChar));

        return payments
            .ApplySorting(query.SortBy, query.IsDescending, SortMap, DefaultSort)
            .ToPagedResultAsync(query, ToDto, cancellationToken);
    }
}
