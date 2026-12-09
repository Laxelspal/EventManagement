namespace EventManagement.Domain.Inputs;

public sealed class UpdateEventInput : EventInput
{
    public string? Slug { get; set; }
}
