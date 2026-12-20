namespace EventManagement.Domain.Constants;

public static class CategoryConstants
{
    public const string DefaultSortBy = "Name asc";

    public static class Errors
    {
        public const string NotFoundFormat = "Category '{0}' was not found.";
        public const string NameRequired = "Category name is required.";
        public const string NameAlphanumericRequired = "Category name must contain alphanumeric characters.";
        public const string DuplicateNameFormat = "A category named '{0}' already exists.";
        public const string DuplicateSlugFormat = "A category with slug '{0}' already exists.";
        public const string CannotDeleteWithEvents = "Cannot delete a category that has events. Deactivate the category instead.";
    }
}
