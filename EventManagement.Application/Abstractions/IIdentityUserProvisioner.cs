using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Users;
using EventManagement.Domain.Entities;

namespace EventManagement.Application.Abstractions;

public interface IIdentityUserProvisioner
{
    Task<ServiceResult<User>> CreateUserAsync(
        CreateIdentityUserRequest request,
        CancellationToken cancellationToken = default);

    Task SyncPhoneNumberAsync(
        Guid domainUserId,
        string? phoneNumber,
        CancellationToken cancellationToken = default);
}
