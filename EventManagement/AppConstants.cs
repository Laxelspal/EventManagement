namespace EventManagement;

public static class AppConstants
{
    public const string DefaultValidationFieldError = "Invalid value.";
    public const string DefaultValidationErrorSummary = "One or more validation errors occurred.";

    public const string OpenApiBearerDescription = "Paste the accessToken returned by POST /api/auth/login.";
    public const string OpenApiDocumentEndpoint = "/openapi/v1.json";
    public const string OpenApiDocumentName = "v1";
    public const string RootRoute = "/";
    public const string SwaggerRoute = "/swagger";

    public const string WebRootFolder = "wwwroot";
    public const string UploadsFolder = "uploads";
    public const string EventsFolder = "events";
}
