using System.ComponentModel.DataAnnotations;
using System.Text;

namespace EventManagement.Options;

public sealed class JwtOptions : IValidatableObject
{
    public const string SectionName = "Jwt";
    public const int MinimumKeyBytes = 32;

    [Required]
    public string Issuer { get; set; } = string.Empty;

    [Required]
    public string Audience { get; set; } = string.Empty;

    [Required]
    public string SecretKey { get; set; } = string.Empty;

    [Range(1, 1440)]
    public int AccessTokenMinutes { get; set; } = 60;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Encoding.UTF8.GetByteCount(SecretKey ?? string.Empty) < MinimumKeyBytes)
        {
            yield return new ValidationResult(
                $"Jwt:SecretKey must be at least {MinimumKeyBytes} bytes. " +
                "Configure it with: dotnet user-secrets set \"Jwt:SecretKey\" \"<random 64+ character value>\"",
                [nameof(SecretKey)]);
        }
    }
}
