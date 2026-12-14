namespace EventManagement.Domain.Constants;

public static class CategoryConstants
{
    public static class Errors
    {
        public const string NameRequired = "Category name is required.";
        public const string NameAlphanumericRequired = "Category name must contain alphanumeric characters.";
        public const string CannotDeleteWithEvents = "Cannot delete a category that has events. Deactivate the category instead.";
    }
}
