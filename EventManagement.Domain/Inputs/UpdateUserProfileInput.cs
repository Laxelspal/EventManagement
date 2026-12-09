namespace EventManagement.Domain.Inputs;

public sealed class UpdateUserProfileInput
{
    public string FullName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
}
