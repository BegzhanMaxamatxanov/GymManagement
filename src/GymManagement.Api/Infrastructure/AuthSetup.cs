using System.Security.Claims;
using System.Text;
using GymManagementApi.Models;
using GymManagementApi.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace GymManagementApi.Infrastructure;

/// <summary>The browser keeps its session in an HttpOnly cookie that scripts cannot read.</summary>
public static class AuthCookie
{
    public const string Name = "apex_auth";

    public static void Append(HttpContext context, string token, TimeSpan lifetime) =>
        context.Response.Cookies.Append(Name, token, Options(context, lifetime));

    public static void Delete(HttpContext context) => context.Response.Cookies.Delete(Name, Options(context, null));

    private static CookieOptions Options(HttpContext context, TimeSpan? lifetime) => new()
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Strict,
        Secure = context.Request.IsHttps,
        Path = "/",
        MaxAge = lifetime
    };
}

public static class AuthSetup
{
    public static void AddClubAuthentication(this WebApplicationBuilder builder)
    {
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        // Configured through options so that the key is read after all configuration sources are in place.
        builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IConfiguration>((options, configuration) =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = configuration["Jwt:Issuer"] ?? "GymManagementApi",
                    ValidAudience = configuration["Jwt:Audience"] ?? "GymManagementApi",
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["Jwt:Key"]!)),
                    ClockSkew = TimeSpan.Zero
                };
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        if (string.IsNullOrEmpty(context.Request.Headers.Authorization)
                            && context.Request.Cookies.TryGetValue(AuthCookie.Name, out var token))
                        {
                            context.Token = token;
                        }
                        return Task.CompletedTask;
                    },
                    OnTokenValidated = ValidateAccountAsync
                };
            });

        builder.Services.AddAuthorization();
    }

    /// <summary>Rejects tokens of deleted or blocked accounts and tokens issued before a security change.</summary>
    private static async Task ValidateAccountAsync(TokenValidatedContext context)
    {
        var principal = context.Principal;
        if (!int.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
        {
            context.Fail("Invalid token.");
            return;
        }

        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
        var account = await db.Users.AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new { u.SecurityStamp, u.IsBlocked, u.DeletedAt, u.Role })
            .FirstOrDefaultAsync(context.HttpContext.RequestAborted);

        if (account == null || account.IsBlocked || account.DeletedAt != null
            || principal!.FindFirstValue(AppClaims.SecurityStamp) != account.SecurityStamp
            || !Enum.TryParse<UserRole>(principal.FindFirstValue(ClaimTypes.Role), out var role) || role != account.Role)
        {
            context.Fail("The session is no longer valid.");
        }
    }
}
