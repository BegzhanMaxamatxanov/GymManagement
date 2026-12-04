using System.Security.Claims;
using GymManagementApi.Common;
using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Services;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementApi.Controllers;

[ApiController]
public abstract class ApiController : ControllerBase
{
    public const string TotalCountHeader = "X-Total-Count";

    /// <summary>The caller, or null for anonymous requests.</summary>
    protected CurrentUser? OptionalCaller =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
        && Enum.TryParse<UserRole>(User.FindFirstValue(ClaimTypes.Role), out var role)
            ? new CurrentUser(id, role)
            : null;

    /// <summary>The caller of an endpoint protected by authorization.</summary>
    protected CurrentUser Caller => OptionalCaller ?? throw new InvalidOperationException("The endpoint requires authentication.");

    protected ActionResult<T> FromResult<T>(ServiceResult<T> result) =>
        result.IsSuccess ? StatusCode(result.StatusCode, result.Data) : Error(result);

    protected ObjectResult FromMessage(ServiceResult result) =>
        result.IsSuccess ? Ok(new { statusCode = result.StatusCode, message = result.ErrorMessage }) : Error(result);

    protected ObjectResult Error<T>(ServiceResult<T> result) =>
        StatusCode(result.StatusCode,
            new ErrorResponse(result.StatusCode, result.ErrorMessage ?? "Не удалось выполнить операцию.", result.ValidationErrors));

    /// <summary>Returns the items of a page and reports the total number of matches in a header.</summary>
    protected OkObjectResult Paged<T>(PagedList<T> page)
    {
        Response.Headers[TotalCountHeader] = page.Total.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return Ok(page.Items);
    }
}
