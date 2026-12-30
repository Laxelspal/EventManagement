namespace EventManagement.Infrastructure.Options;

public static class CloudinaryConstants
{
    public const string SectionName = "Cloudinary";
    public const string DefaultFolder = "event-management/events";
    public const string DeleteResultOk = "ok";
    public const string DeleteResultNotFound = "not found";

    public static class Errors
    {
        public const string IncompleteConfiguration =
            "Cloudinary configuration is incomplete. Set Cloudinary:CloudName, Cloudinary:ApiKey, and Cloudinary:ApiSecret.";
        public const string UploadFailedFormat = "Cloudinary image upload failed: {0}";
        public const string MissingUploadMetadata =
            "Cloudinary upload succeeded without returning a secure URL or public ID.";
    }
}
