using System.Linq.Dynamic.Core;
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
    public PaymentRepository(AppDbContext dbContext) : base(dbContext)
    {
    }

    public Task<Payment?> GetByIdempotencyKeyAsync(
        Guid registrationId,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
        => QueryWithDetails()
            .FirstOrDefaultAsync(
                p => p.RegistrationId == registrationId && p.IdempotencyKey == idempotencyKey,
                cancellationToken);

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

    public async Task<IReadOnlyList<Payment>> GetHistoryByRegistrationIdAsync(
        Guid registrationId,
        CancellationToken cancellationToken = default)
        => await QueryWithDetails()
            .Where(p => p.RegistrationId == registrationId)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task<Payment?> GetDetailsByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
        => QueryWithDetails()
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task<PagedResultDto<Payment>> SearchAsync(
        PaymentQueryParameters query,
        PaymentScope scope,
        CancellationToken cancellationToken = default)
    {
        var search = query.GetNormalizedSearch();

        var payments = QueryWithDetails()
            .WhereIf(scope.UserId.HasValue, p => p.Registration.UserId == scope.UserId!.Value)
            .WhereIf(query.RegistrationId.HasValue, p => p.RegistrationId == query.RegistrationId!.Value)
            .WhereIf(query.EventId.HasValue, p => p.Registration.EventId == query.EventId!.Value)
            .WhereIf(query.Status.HasValue, p => p.Status == query.Status!.Value)
            .WhereIf(query.Method.HasValue, p => p.Method == query.Method!.Value)
            .WhereIf(query.FromDateUtc.HasValue, p => p.CreatedAt >= query.FromDateUtc!.Value)
            .WhereIf(query.ToDateUtc.HasValue, p => p.CreatedAt <= query.ToDateUtc!.Value)
            .WhereIf(
                search is not null,
                p => (p.TransactionReference != null && p.TransactionReference.Contains(search!)) ||
                     p.Registration.TicketCode.Contains(search!) ||
                     p.Registration.Event.Title.Contains(search!) ||
                     p.Registration.User.FullName.Contains(search!) ||
                     p.Registration.User.Email.Contains(search!))
            .OrderBy(string.IsNullOrWhiteSpace(query.SortBy) ? "CreatedAt desc" : query.SortBy);

        return payments.ToPagedResultAsync(query, cancellationToken);
    }

    private IQueryable<Payment> QueryWithDetails()
        => DbSet.AsNoTracking()
            .Include(p => p.Registration)
                .ThenInclude(r => r.Event)
            .Include(p => p.Registration)
                .ThenInclude(r => r.User);
}
