using System.ComponentModel.DataAnnotations;

namespace EventManagement.Application.DTOs.Common;

public class PaginationDto
{
    public const int DefaultSkip = 0;
    public const int DefaultTake = 10;
    public const int MaxTake = 100;

    public string? Search { get; set; }
    public string? SortBy { get; set; }
    public bool IsDescending { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Skip must be greater than or equal to 0.")]
    public int Skip { get; set; } = DefaultSkip;

    [Range(1, MaxTake, ErrorMessage = "Take must be between 1 and 100.")]
    public int Take { get; set; } = DefaultTake;

    public string? GetNormalizedSearch()
        => string.IsNullOrWhiteSpace(Search) ? null : Search.Trim();

    public string? GetNormalizedSortBy(string? fallback = null)
        => string.IsNullOrWhiteSpace(SortBy) ? fallback : SortBy.Trim();

    public int GetNormalizedSkip()
        => Math.Max(DefaultSkip, Skip);

    public int GetNormalizedTake()
        => Math.Clamp(Take, 1, MaxTake);
}
