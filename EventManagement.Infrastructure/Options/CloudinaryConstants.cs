namespace EventManagement.Infrastructure.Options;

public static class CloudinaryConstants
{
    public const string SectionName = "Cloudinary";
    public const string DefaultFolder = "event-management/events";

    public static class Errors
    {
        public const string IncompleteConfiguration =
            "Cloudinary configuration is incomplete. Set Cloudinary:CloudName, Cloudinary:ApiKey, and Cloudinary:ApiSecret.";
    }
}
