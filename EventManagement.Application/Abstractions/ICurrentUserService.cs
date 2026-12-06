namespace EventManagement.Application.Abstractions;

public interface ICurrentUserService
{
    Guid? UserId { get; }
    bool IsInRole(string role);
}
