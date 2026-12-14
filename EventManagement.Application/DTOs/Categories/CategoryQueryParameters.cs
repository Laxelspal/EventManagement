namespace EventManagement.Application.DTOs.Categories;

public sealed class CategoryQueryParameters
{
    public bool IncludeInactive { get; set; }
    public string? SortBy { get; set; }
}
