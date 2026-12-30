using System.ComponentModel.DataAnnotations;

namespace EventManagement.Infrastructure.Options;

public sealed class CloudinaryOptions
{
    public const string SectionName = CloudinaryConstants.SectionName;

    [Required]
    public string CloudName { get; set; } = string.Empty;

    [Required]
    public string ApiKey { get; set; } = string.Empty;

    [Required]
    public string ApiSecret { get; set; } = string.Empty;

    public string Folder { get; set; } = CloudinaryConstants.DefaultFolder;
}
