using EventManagement.Application.Common;
using EventManagement.Application.DTOs.Common;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.Controllers;

public abstract class ApiControllerBase : ControllerBase
{
    protected ActionResult<ApiResponse<T>> FromResult<T>(ServiceResult<T> result)
    {
        if (result.IsSuccess)
        {
            return StatusCode(result.StatusCode, ApiResponse<T>.Ok(result.Data));
        }

        return StatusCode(result.StatusCode, ApiResponse<T>.Fail(result.Error ?? "Request failed."));
    }

    protected ActionResult<ApiResponse<T>> FromCreatedResult<T>(
        ServiceResult<T> result,
        string actionName,
        Func<T, object?> routeValuesFactory)
    {
        if (result.IsSuccess)
        {
            return CreatedAtAction(
                actionName,
                routeValuesFactory(result.Data!),
                ApiResponse<T>.Ok(result.Data));
        }

        return StatusCode(result.StatusCode, ApiResponse<T>.Fail(result.Error ?? "Request failed."));
    }

    protected ActionResult<ApiResponse<object>> FromResult(ServiceResult result)
    {
        if (result.IsSuccess)
        {
            return StatusCode(result.StatusCode, ApiResponse<object>.Ok(null));
        }

        return StatusCode(result.StatusCode, ApiResponse<object>.Fail(result.Error ?? "Request failed."));
    }
}
