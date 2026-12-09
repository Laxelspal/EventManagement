namespace EventManagement.Application.DTOs.Events;

public sealed record EventVisibilityContext(
    Guid? ViewerOrganizerId,
    bool IncludeAllStatuses,
    Guid? CurrentUserId = null);
