using FluentValidation;
using Microsoft.AspNetCore.Http;

namespace GymManagementApi.Services;

public static class ValidationExtensions
{
    /// <summary>Returns null when the value is valid, otherwise a ready-made 400 result.</summary>
    public static async Task<ServiceResult<T>?> CheckAsync<TModel, T>(this IValidator<TModel> validator, TModel model)
    {
        var validation = await validator.ValidateAsync(model);
        return validation.IsValid
            ? null
            : ServiceResult<T>.Failure(validation.Errors[0].ErrorMessage, StatusCodes.Status400BadRequest, validation.ToDictionary());
    }
}
