namespace EventManagement.Domain.Constants;

public static class EventConstants
{
    public const string DefaultSortBy = "StartAtUtc asc";
    public const string DefaultCurrency = "USD";
    public const string DefaultOnlineVenueName = "Online";
    public const string FallbackSlug = "event";
    public const int IsoCurrencyCodeLength = 3;

    public const long MaxImageSizeBytes = 5 * 1024 * 1024;
    public const string WebRootFolder = "wwwroot";
    public const string UploadsFolder = "uploads";
    public const string EventsSubfolder = "events";
    public const string RelativeImageUrlPrefix = "/uploads/events/";

    public const string JpgExtension = ".jpg";
    public const string JpegExtension = ".jpeg";
    public const string PngExtension = ".png";
    public const string WebpExtension = ".webp";

    public const string JpegMimeType = "image/jpeg";
    public const string JpgMimeType = "image/jpg";
    public const string PngMimeType = "image/png";
    public const string WebpMimeType = "image/webp";

    public static class Errors
    {
        public const string NotFoundFormat = "Event '{0}' was not found.";
        public const string CreateAuthRequired = "Authentication is required to create an event.";
        public const string ManageForbidden = "You do not have permission to manage this event.";
        public const string InvalidStatus = "Invalid event status.";
        public const string CannotUpdateWithStatusFormat = "Cannot update an event with status '{0}'.";
        public const string CannotChangeStatusFormat = "Cannot change status of a {0} event.";
        public const string CannotUpdateImageWithStatusFormat = "Cannot update the image of an event with status '{0}'.";
        public const string CannotRemoveImageWithStatusFormat = "Cannot remove the image of an event with status '{0}'.";
        public const string DraftMustBePublishedBeforeCompleted = "A draft event must be published before it can be marked as completed.";
        public const string CannotRevertPublishedWithActiveRegistrations = "Cannot revert a published event to draft while active registrations exist.";
        public const string AlreadyCancelled = "Event is already cancelled.";
        public const string CannotCancelCompleted = "Completed events cannot be cancelled.";
        public const string CannotDeleteWithRegistrations = "Cannot delete an event that has existing registrations. Cancel the event instead.";
        public const string CapacityBelowActiveRegistrationsFormat = "Capacity cannot be reduced below active registration count ({0}).";

        public const string ImageRequired = "An image file is required.";
        public const string ImageTooLarge = "Event image must be 5 MB or smaller.";
        public const string InvalidImageExtension = "Only JPG, JPEG, PNG, and WEBP images are allowed.";
        public const string InvalidImageContentType = "Invalid image content type. Only JPG, PNG, and WEBP are allowed.";
        public const string InvalidImageSignature = "Uploaded file content does not match a valid JPG, PNG, or WEBP image.";

        public const string TitleRequired = "Event title is required.";
        public const string DescriptionRequired = "Event description is required.";
        public const string VenueNameRequired = "Venue name is required for in-person events.";
        public const string OnlineUrlRequired = "Online URL is required for online events.";
        public const string EndAfterStart = "EndAtUtc must be after StartAtUtc.";
        public const string StartInFuture = "StartAtUtc must be in the future.";
        public const string RegistrationWindowPairRequired = "Both RegistrationStartAtUtc and RegistrationEndAtUtc must be specified together.";
        public const string RegistrationEndAfterStart = "RegistrationEndAtUtc must be after RegistrationStartAtUtc.";
        public const string RegistrationEndBeforeEventStart = "RegistrationEndAtUtc cannot be after StartAtUtc.";
        public const string CapacityPositive = "Capacity must be greater than zero.";
        public const string TicketPriceNonNegative = "TicketPrice cannot be negative.";
        public const string InvalidCurrencyCode = "Currency must be a 3-letter ISO code.";
        public const string UseCancelEndpoint = "Use the cancel endpoint to cancel an event.";
        public const string CannotCreateCompleted = "Cannot create an event directly in Completed status.";
        public const string CategoryInvalidOrInactive = "Selected category does not exist or is inactive.";
    }
}
