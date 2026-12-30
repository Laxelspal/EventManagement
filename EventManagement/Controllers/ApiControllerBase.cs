using EventManagement.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.Controllers;

public abstract class ApiControllerBase : ControllerBase
{
    protected ActionResult<T> FromResult<T>(ServiceResult<T> result)
    {
        if (result.IsSuccess)
        {
            return StatusCode(result.StatusCode, result.Data);
        }

        return Problem(
            detail: result.Error ?? "Request failed.",
            statusCode: result.StatusCode);
    }

    protected ActionResult<T> FromCreatedResult<T>(
        ServiceResult<T> result,
        string actionName,
        Func<T, object?> routeValuesFactory)
    {
        if (result.IsSuccess)
        {
            return CreatedAtAction(
                actionName,
                routeValuesFactory(result.Data!),
                result.Data);
        }

        return Problem(
            detail: result.Error ?? "Request failed.",
            statusCode: result.StatusCode);
    }

    protected IActionResult FromResult(ServiceResult result)
    {
        if (result.IsSuccess)
        {
            return StatusCode(result.StatusCode);
        }

        return Problem(
            detail: result.Error ?? "Request failed.",
            statusCode: result.StatusCode);
    }
}
