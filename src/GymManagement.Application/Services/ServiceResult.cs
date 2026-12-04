using Microsoft.AspNetCore.Http;

namespace GymManagementApi.Services;

public class ServiceResult<T>
{
    public bool IsSuccess { get; set; }
    public int StatusCode { get; set; } = StatusCodes.Status200OK;
    public string? ErrorMessage { get; set; }
    public IDictionary<string, string[]>? ValidationErrors { get; set; }
    public T? Data { get; set; }

    public static ServiceResult<T> Success(T data, int statusCode = StatusCodes.Status200OK) =>
        new() { IsSuccess = true, StatusCode = statusCode, Data = data };

    public static ServiceResult<T> Failure(string message, int statusCode = StatusCodes.Status400BadRequest, IDictionary<string, string[]>? errors = null) =>
        new() { IsSuccess = false, StatusCode = statusCode, ErrorMessage = message, ValidationErrors = errors };

    public static ServiceResult<T> NotFound(string message) => Failure(message, StatusCodes.Status404NotFound);

    public static ServiceResult<T> Forbidden(string message) => Failure(message, StatusCodes.Status403Forbidden);

    public static ServiceResult<T> Conflict(string message) => Failure(message, StatusCodes.Status409Conflict);

    /// <summary>Carries a failure over to a result of another type.</summary>
    public ServiceResult<TOther> As<TOther>() =>
        ServiceResult<TOther>.Failure(ErrorMessage ?? "Не удалось выполнить операцию.", StatusCode, ValidationErrors);
}

/// <summary>A result without a payload; <see cref="ServiceResult{T}.ErrorMessage"/> carries the success note.</summary>
public class ServiceResult : ServiceResult<object>
{
    public static ServiceResult Ok(string message) =>
        new() { IsSuccess = true, StatusCode = StatusCodes.Status200OK, ErrorMessage = message };

    public static new ServiceResult Failure(string message, int statusCode = StatusCodes.Status400BadRequest, IDictionary<string, string[]>? errors = null) =>
        new() { IsSuccess = false, StatusCode = statusCode, ErrorMessage = message, ValidationErrors = errors };
}
