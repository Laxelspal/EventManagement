using EventManagement.Application.DTOs.Common;
using EventManagement.Application.DTOs.Users;
using EventManagement.Domain.Entities;

namespace EventManagement.Application.Abstractions;

public interface IUserRepository : IRepository<User>
{
    Task<PagedResultDto<UserSummaryDto>> SearchAsync(
        UserQueryParameters query,
        CancellationToken cancellationToken = default);

    Task<UserDetailsDto?> GetDetailsByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}
