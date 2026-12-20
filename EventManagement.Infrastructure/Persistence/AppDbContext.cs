using EventManagement.Application.Abstractions;
using EventManagement.Domain.Common;
using EventManagement.Domain.Entities;
using EventManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using System.Reflection;

namespace EventManagement.Infrastructure.Persistence;

public class AppDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>, IUnitOfWork
{
    private static readonly SemaphoreSlim SqliteTransactionGate = new(1, 1);

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<User> DomainUsers => Set<User>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<Registration> Registrations => Set<Registration>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Attendance> Attendances => Set<Attendance>();
    public DbSet<Notification> Notifications => Set<Notification>();

    public async Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken = default)
    {
        var useSqliteGate = !Database.IsSqlServer();
        if (useSqliteGate)
        {
            await SqliteTransactionGate.WaitAsync(cancellationToken);
        }

        try
        {
            var strategy = Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
                try
                {
                    var result = await operation(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                    return result;
                }
                catch
                {
                    await transaction.RollbackAsync(cancellationToken);
                    throw;
                }
            });
        }
        finally
        {
            if (useSqliteGate)
            {
                SqliteTransactionGate.Release();
            }
        }
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        ApplyBaseEntityConventions(builder);
        ApplySqliteDecimalConversions(builder);
    }

    private void ApplySqliteDecimalConversions(ModelBuilder builder)
    {
        if (Database.ProviderName != "Microsoft.EntityFrameworkCore.Sqlite")
        {
            return;
        }

        var decimalConverter = new ValueConverter<decimal, double>(v => (double)v, v => (decimal)v);
        var nullableDecimalConverter = new ValueConverter<decimal?, double?>(
            v => v.HasValue ? (double)v.Value : null,
            v => v.HasValue ? (decimal)v.Value : null);

        foreach (var property in builder.Model.GetEntityTypes().SelectMany(t => t.GetProperties()))
        {
            if (property.ClrType == typeof(decimal))
            {
                property.SetValueConverter(decimalConverter);
            }
            else if (property.ClrType == typeof(decimal?))
            {
                property.SetValueConverter(nullableDecimalConverter);
            }
        }
    }

    private static void ApplyBaseEntityConventions(ModelBuilder builder)
    {
        var configureMethod = typeof(AppDbContext).GetMethod(
            nameof(ConfigureBaseEntity),
            BindingFlags.NonPublic | BindingFlags.Static)!;

        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            if (typeof(BaseEntity).IsAssignableFrom(entityType.ClrType))
            {
                configureMethod
                    .MakeGenericMethod(entityType.ClrType)
                    .Invoke(null, new object[] { builder });
            }
        }
    }

    private static void ConfigureBaseEntity<TEntity>(ModelBuilder builder)
        where TEntity : BaseEntity
    {
        var entity = builder.Entity<TEntity>();
        entity.Property(e => e.CreatedAt).IsRequired();
        entity.Property(e => e.IsDeleted).HasDefaultValue(false);
        entity.HasIndex(e => e.IsDeleted);
        entity.HasQueryFilter(e => !e.IsDeleted);
    }
}
