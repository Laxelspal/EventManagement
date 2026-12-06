using System.Text.Json;
using EventManagement.Application.DTOs.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Middleware;

public sealed class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;

    public GlobalExceptionMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (OperationCanceledException ex) when (context.RequestAborted.IsCancellationRequested)
        {
            _logger.LogInformation(
                ex,
                "Request aborted by client for {Method} {Path} (TraceId: {TraceId})",
                context.Request.Method,
                context.Request.Path,
                context.TraceIdentifier);

            if (!context.Response.HasStarted)
            {
                context.Response.StatusCode = 499;
            }
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var (statusCode, errorMessage, logAsError) = MapException(exception);

        if (logAsError)
        {
            _logger.LogError(
                exception,
                "Unhandled exception while processing {Method} {Path} (TraceId: {TraceId})",
                context.Request.Method,
                context.Request.Path,
                context.TraceIdentifier);
        }
        else
        {
            _logger.LogWarning(
                exception,
                "Handled exception ({StatusCode}) while processing {Method} {Path} (TraceId: {TraceId})",
                statusCode,
                context.Request.Method,
                context.Request.Path,
                context.TraceIdentifier);
        }

        if (context.Response.HasStarted)
        {
            return;
        }

        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        await context.Response.WriteAsJsonAsync(
            ApiResponse<object>.Fail(errorMessage),
            context.RequestAborted);
    }

    private static (int StatusCode, string ErrorMessage, bool LogAsError) MapException(Exception exception)
    {
        return exception switch
        {
            BadHttpRequestException or JsonException => (
                StatusCodes.Status400BadRequest,
                "The request payload is invalid or malformed.",
                false),

            ArgumentException => (
                StatusCodes.Status400BadRequest,
                "One or more request arguments are invalid.",
                false),

            KeyNotFoundException => (
                StatusCodes.Status404NotFound,
                "The requested resource was not found.",
                false),

            UnauthorizedAccessException => (
                StatusCodes.Status401Unauthorized,
                "Unauthorized access.",
                false),

            DbUpdateConcurrencyException => (
                StatusCodes.Status409Conflict,
                "The record was modified by another operation. Please refresh and try again.",
                false),

            DbUpdateException dbEx when IsUniqueConstraintViolation(dbEx) => (
                StatusCodes.Status409Conflict,
                "A record with the same unique value already exists.",
                false),

            DbUpdateException dbEx when IsForeignKeyViolation(dbEx) => (
                StatusCodes.Status409Conflict,
                "The operation could not be completed because of a related data constraint.",
                false),

            DbUpdateException or SqlException => (
                StatusCodes.Status500InternalServerError,
                "A database error occurred while processing your request.",
                true),

            _ => (
                StatusCodes.Status500InternalServerError,
                "An unexpected error occurred.",
                true)
        };
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException ex)
    {
        if (ex.InnerException is SqlException sqlException)
        {
            return sqlException.Number is 2601 or 2627;
        }

        return ex.InnerException?.Message.Contains(
            "UNIQUE constraint failed",
            StringComparison.OrdinalIgnoreCase) == true;
    }

    private static bool IsForeignKeyViolation(DbUpdateException ex)
    {
        if (ex.InnerException is SqlException sqlException)
        {
            return sqlException.Number == 547;
        }

        return ex.InnerException?.Message.Contains(
            "FOREIGN KEY constraint failed",
            StringComparison.OrdinalIgnoreCase) == true;
    }
}
