namespace EventManagement.Domain.Inputs;

public sealed class CreateEventInput : EventInput
{
    public Guid OrganizerId { get; set; }
    public string Slug { get; set; } = string.Empty;
}
