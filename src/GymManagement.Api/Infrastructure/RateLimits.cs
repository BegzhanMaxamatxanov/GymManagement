using System.Threading.RateLimiting;
using GymManagementApi.DTOs;
using Microsoft.AspNetCore.RateLimiting;

namespace GymManagementApi.Infrastructure;

public static class RateLimits
{
    /// <summary>Anonymous endpoints that check passwords or codes, or send e-mail.</summary>
    public const string Auth = "auth";

    private const int DefaultAuthPerMinute = 20;

    public static void AddClubRateLimiting(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
                await context.HttpContext.Response.WriteAsJsonAsync(
                    new ErrorResponse(StatusCodes.Status429TooManyRequests, "Слишком много запросов. Повторите через минуту."),
                    cancellationToken);
            options.AddPolicy(Auth, context =>
            {
                var limit = context.RequestServices.GetRequiredService<IConfiguration>()
                    .GetValue("RateLimits:AuthPerMinute", DefaultAuthPerMinute);
                return RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = limit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 });
            });
        });
}
