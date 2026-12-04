using GymManagementApi.DTOs;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GymManagementApi.Infrastructure;

public static class ErrorHandling
{
    public static void UseClubErrorHandling(this WebApplication app) =>
        app.Use(async (context, next) =>
        {
            try
            {
                await next();
            }
            catch (Exception ex) when (!context.Response.HasStarted)
            {
                var (status, message) = Describe(ex);
                var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
                if (status >= 500) logger.LogError(ex, "Unhandled exception");
                else logger.LogWarning(ex, "Request rejected with {Status}", status);

                context.Response.Clear();
                context.Response.StatusCode = status;
                await context.Response.WriteAsJsonAsync(new ErrorResponse(status, message));
            }
        });

    private static (int Status, string Message) Describe(Exception ex) => ex switch
    {
        DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg } =>
            (StatusCodes.Status409Conflict, pg.ConstraintName switch
            {
                "UX_SessionBookings_ActiveSlot" => "Это время у выбранного тренера уже занято. Выберите другой слот.",
                "UX_SessionBookings_UserSlot" => "У клиента уже есть активная запись на эту дату и время.",
                _ => "Запись с такими уникальными данными уже существует."
            }),
        BadHttpRequestException bad => (bad.StatusCode, "Некорректный запрос."),
        _ => (StatusCodes.Status500InternalServerError, "Внутренняя ошибка сервера. Повторите попытку позже.")
    };
}
