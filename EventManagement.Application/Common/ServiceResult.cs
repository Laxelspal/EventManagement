namespace EventManagement.Application.Common;

public class ServiceResult
{
    protected ServiceResult(bool isSuccess, int statusCode, string? error)
    {
        IsSuccess = isSuccess;
        StatusCode = statusCode;
        Error = error;
    }

    public bool IsSuccess { get; }
    public int StatusCode { get; }
    public string? Error { get; }

    public static ServiceResult Ok() => new(true, 200, null);
    public static ServiceResult BadRequest(string error) => new(false, 400, error);
    public static ServiceResult Unauthorized(string error) => new(false, 401, error);
    public static ServiceResult Forbidden(string error) => new(false, 403, error);
    public static ServiceResult NotFound(string error) => new(false, 404, error);
    public static ServiceResult Conflict(string error) => new(false, 409, error);
}

public sealed class ServiceResult<T> : ServiceResult
{
    private ServiceResult(bool isSuccess, int statusCode, T? data, string? error)
        : base(isSuccess, statusCode, error)
    {
        Data = data;
    }

    public T? Data { get; }

    public static ServiceResult<T> Ok(T data) => new(true, 200, data, null);
    public static ServiceResult<T> Created(T data) => new(true, 201, data, null);
    public new static ServiceResult<T> BadRequest(string error) => new(false, 400, default, error);
    public new static ServiceResult<T> Unauthorized(string error) => new(false, 401, default, error);
    public new static ServiceResult<T> Forbidden(string error) => new(false, 403, default, error);
    public new static ServiceResult<T> NotFound(string error) => new(false, 404, default, error);
    public new static ServiceResult<T> Conflict(string error) => new(false, 409, default, error);
}
