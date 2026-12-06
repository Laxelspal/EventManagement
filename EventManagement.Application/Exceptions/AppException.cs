namespace EventManagement.Application.Exceptions;

public abstract class AppException : Exception
{
    protected AppException(string message, int statusCode, string title)
        : base(message)
    {
        StatusCode = statusCode;
        Title = title;
    }

    public int StatusCode { get; }
    public string Title { get; }
}

public sealed class NotFoundException : AppException
{
    public NotFoundException(string message)
        : base(message, 404, "Resource Not Found")
    {
    }
}

public sealed class UnauthorizedException : AppException
{
    public UnauthorizedException(string message)
        : base(message, 401, "Unauthorized")
    {
    }
}

public sealed class ForbiddenException : AppException
{
    public ForbiddenException(string message)
        : base(message, 403, "Forbidden")
    {
    }
}

public sealed class ConflictException : AppException
{
    public ConflictException(string message)
        : base(message, 409, "Conflict")
    {
    }
}

public sealed class BusinessValidationException : AppException
{
    public BusinessValidationException(IDictionary<string, string[]> errors)
        : base("One or more validation errors occurred.", 400, "Validation Error")
    {
        Errors = errors;
    }

    public BusinessValidationException(string field, string errorMessage)
        : this(new Dictionary<string, string[]> { { field, new[] { errorMessage } } })
    {
    }

    public IDictionary<string, string[]> Errors { get; }
}
