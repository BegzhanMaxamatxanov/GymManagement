using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using GymManagementApi;
using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Implementations;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services.Implementations;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

var builder = WebApplication.CreateBuilder(args);

// 1. Controllers & JSON settings
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

// 2. Consistent validation error response format
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var errors = context.ModelState
            .Where(e => e.Value?.Errors.Count > 0)
            .ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value!.Errors.Select(e => e.ErrorMessage).ToArray()
            );

        var firstErrorMessage = errors.Values.FirstOrDefault()?.FirstOrDefault() ?? "Validation failed.";
        var response = new ErrorResponse(StatusCodes.Status400BadRequest, firstErrorMessage, errors);
        return new BadRequestObjectResult(response);
    };
});

// 3. Database configuration (PostgreSQL)
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// 4. Repositories Registration
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<ITrainerRepository, TrainerRepository>();
builder.Services.AddScoped<IExerciseRepository, ExerciseRepository>();
builder.Services.AddScoped<IMembershipRepository, MembershipRepository>();
builder.Services.AddScoped<IWorkoutPlanRepository, WorkoutPlanRepository>();
builder.Services.AddScoped<ICheckInRepository, CheckInRepository>();
builder.Services.AddScoped<IWalletRepository, WalletRepository>();
builder.Services.AddScoped<IBookingRepository, BookingRepository>();
builder.Services.AddScoped<IStaffInviteRepository, StaffInviteRepository>();
builder.Services.AddScoped<IPhoneOtpRepository, PhoneOtpRepository>();

// 5. Business Logic Services Registration
builder.Services.AddSingleton<IEmailVerificationService, EmailVerificationService>();
builder.Services.AddScoped<IOtpDeliveryService, OtpDeliverySender>();
builder.Services.AddScoped<IJwtService, JwtService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ITrainerService, TrainerService>();
builder.Services.AddScoped<IExerciseService, ExerciseService>();
builder.Services.AddScoped<IMembershipService, MembershipService>();
builder.Services.AddScoped<IWorkoutPlanService, WorkoutPlanService>();
builder.Services.AddScoped<ICheckInService, CheckInService>();
builder.Services.AddScoped<IWalletService, WalletService>();
builder.Services.AddScoped<IAnalyticsService, AnalyticsService>();
builder.Services.AddScoped<IBookingService, BookingService>();

// 6. Authentication & JWT Configuration
var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.Length < 32)
{
    throw new InvalidOperationException("Jwt:Key configuration is missing or must be at least 32 characters.");
}
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "GymManagementApi";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "GymManagementApi";

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization();

// 7. FluentValidation & HealthChecks
builder.Services.AddValidatorsFromAssemblyContaining<GymManagementApi.Validators.StartRegisterValidator>();
builder.Services.AddHealthChecks();

// 8. Swagger with JWT Authentication
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "GymManagementApi",
        Version = "v1",
        Description = "Gym Management REST API with JWT Authentication"
    });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Enter token directly.",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT"
    });

    var schemeReference = new OpenApiSecuritySchemeReference("Bearer");
    c.AddSecurityRequirement(_ => new OpenApiSecurityRequirement
    {
        { schemeReference, new List<string>() }
    });
});

var app = builder.Build();

// 9. Global Exception Handling Middleware
app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException pgEx && pgEx.SqlState == "23505")
    {
        var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
        logger.LogWarning(ex, "Unique constraint violation: {Message}", pgEx.MessageText);

        context.Response.ContentType = "application/json";
        context.Response.StatusCode = StatusCodes.Status409Conflict;

        var msg = string.Equals(pgEx.ConstraintName, "UX_SessionBookings_ActiveSlot", StringComparison.OrdinalIgnoreCase)
            ? "Это время у выбранного тренера уже занято. Выберите другой слот."
            : "Ресурс с такими уникальными данными уже существует.";

        var errorResponse = new ErrorResponse(
            StatusCodes.Status409Conflict,
            msg
        );

        var json = JsonSerializer.Serialize(errorResponse, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        await context.Response.WriteAsync(json);
    }
    catch (Exception ex)
    {
        var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Unhandled exception: {Message}", ex.Message);

        context.Response.ContentType = "application/json";
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;

        var errorResponse = new ErrorResponse(
            StatusCodes.Status500InternalServerError,
            "An unexpected error occurred. Please try again later."
        );

        var json = JsonSerializer.Serialize(errorResponse, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        await context.Response.WriteAsync(json);
    }
});

// 10. Swagger UI
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "GymManagementApi v1");
    c.RoutePrefix = "swagger"; // Swagger UI at /swagger
});

app.UseDefaultFiles();
app.UseStaticFiles();

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

// 11. Database Migration and Seeder on Startup
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var logger = services.GetRequiredService<ILogger<Program>>();
    try
    {
        var db = services.GetRequiredService<AppDbContext>();
        if (db.Database.IsRelational())
        {
            await db.Database.EnsureCreatedAsync();
            await db.Database.ExecuteSqlRawAsync("""
                ALTER TABLE "Memberships" ADD COLUMN IF NOT EXISTS "FrozenAt" timestamp with time zone NULL;
                ALTER TABLE "Memberships" ADD COLUMN IF NOT EXISTS "FreezeCount" integer NOT NULL DEFAULT 0;
                ALTER TABLE "Trainers" ADD COLUMN IF NOT EXISTS "UserId" integer NULL;
                CREATE TABLE IF NOT EXISTS "SessionBookings" (
                    "Id" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                    "UserId" integer NOT NULL REFERENCES "Users"("Id") ON DELETE CASCADE,
                    "TrainerId" integer NOT NULL REFERENCES "Trainers"("Id") ON DELETE CASCADE,
                    "SessionDate" text NOT NULL,
                    "TimeSlot" text NOT NULL,
                    "SessionType" text NOT NULL DEFAULT '1on1',
                    "Status" text NOT NULL DEFAULT 'Pending',
                    "Notes" text NOT NULL DEFAULT '',
                    "CreatedAt" timestamp with time zone NOT NULL DEFAULT (now() AT TIME ZONE 'utc')
                );
                CREATE INDEX IF NOT EXISTS "IX_SessionBookings_TrainerId_SessionDate" ON "SessionBookings" ("TrainerId", "SessionDate");
                CREATE INDEX IF NOT EXISTS "IX_SessionBookings_UserId" ON "SessionBookings" ("UserId");
                CREATE UNIQUE INDEX IF NOT EXISTS "UX_SessionBookings_ActiveSlot"
                ON "SessionBookings" ("TrainerId", "SessionDate", "TimeSlot")
                WHERE "Status" IN ('Pending', 'Confirmed');
                UPDATE "Trainers" t
                SET "UserId" = u."Id"
                FROM "Users" u
                WHERE t."UserId" IS NULL
                  AND u."Role" = 'Trainer'
                  AND LOWER(TRIM(t."Name")) = LOWER(TRIM(u."Name"));
                CREATE TABLE IF NOT EXISTS "StaffInvites" (
                    "Id" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                    "Code" text NOT NULL UNIQUE,
                    "Role" text NOT NULL,
                    "Note" text NOT NULL DEFAULT '',
                    "MaxUses" integer NOT NULL DEFAULT 1,
                    "UsedCount" integer NOT NULL DEFAULT 0,
                    "IsActive" boolean NOT NULL DEFAULT true,
                    "CreatedByUserId" integer NULL,
                    "CreatedByName" text NULL,
                    "UsedByEmail" text NULL,
                    "CreatedAt" timestamp with time zone NOT NULL DEFAULT (now() AT TIME ZONE 'utc'),
                    "ExpiresAt" timestamp with time zone NULL,
                    "UsedAt" timestamp with time zone NULL
                );
                ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "PhoneNumber" text NULL;
                ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "IsPhoneVerified" boolean NOT NULL DEFAULT false;
                DO $$
                BEGIN
                    IF NOT EXISTS (
                        SELECT 1 FROM information_schema.columns
                        WHERE table_name = 'Users' AND column_name = 'TwoFactorEnabled'
                    ) THEN
                        ALTER TABLE "Users" ADD COLUMN "TwoFactorEnabled" boolean NOT NULL DEFAULT true;
                        UPDATE "Users" SET "TwoFactorEnabled" = false WHERE LOWER("Email") LIKE '%@gym.com';
                    END IF;
                    IF NOT EXISTS (
                        SELECT 1 FROM information_schema.columns
                        WHERE table_name = 'Users' AND column_name = 'IsEmailVerified'
                    ) THEN
                        ALTER TABLE "Users" ADD COLUMN "IsEmailVerified" boolean NOT NULL DEFAULT false;
                        UPDATE "Users" SET "IsEmailVerified" = true;
                    END IF;
                    IF NOT EXISTS (
                        SELECT 1 FROM information_schema.columns
                        WHERE table_name = 'Users' AND column_name = 'IsRegistrationCompleted'
                    ) THEN
                        ALTER TABLE "Users" ADD COLUMN "IsRegistrationCompleted" boolean NOT NULL DEFAULT true;
                    END IF;
                END $$;
                ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "RegistrationToken" text NULL;
                ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "RegistrationTokenExpiresAtUnix" bigint NOT NULL DEFAULT 0;
                ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "TrainerApprovalStatus" text NOT NULL DEFAULT 'None';
                ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "RequestedSpecialization" text NULL;
                ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "RequestedExperienceYears" integer NOT NULL DEFAULT 0;
                ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "RequestedBio" text NULL;
                ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "TrainerRequestedAt" timestamp with time zone NULL;
                CREATE UNIQUE INDEX IF NOT EXISTS "UX_Users_PhoneNumber" ON "Users" ("PhoneNumber") WHERE "PhoneNumber" IS NOT NULL;
                CREATE INDEX IF NOT EXISTS "IX_Users_RegistrationToken" ON "Users" ("RegistrationToken") WHERE "RegistrationToken" IS NOT NULL;
                CREATE TABLE IF NOT EXISTS "PhoneOtpCodes" (
                    "Id" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                    "TargetEmail" text NOT NULL DEFAULT '',
                    "Channel" text NOT NULL DEFAULT 'Email',
                    "Purpose" text NOT NULL,
                    "CodeSalt" text NOT NULL,
                    "CodeHash" text NOT NULL,
                    "ChallengeToken" text NOT NULL UNIQUE,
                    "TargetUserId" integer NULL,
                    "TargetRole" text NULL,
                    "ExpiresAt" timestamp with time zone NOT NULL,
                    "FailedAttempts" integer NOT NULL DEFAULT 0,
                    "MaxAttempts" integer NOT NULL DEFAULT 5,
                    "IsUsed" boolean NOT NULL DEFAULT false,
                    "CreatedAt" timestamp with time zone NOT NULL DEFAULT (now() AT TIME ZONE 'utc'),
                    "CreatedAtUnix" bigint NOT NULL DEFAULT 0,
                    "ExpiresAtUnix" bigint NOT NULL DEFAULT 0
                );
                ALTER TABLE "PhoneOtpCodes" ADD COLUMN IF NOT EXISTS "TargetEmail" text NOT NULL DEFAULT '';
                ALTER TABLE "PhoneOtpCodes" ADD COLUMN IF NOT EXISTS "Channel" text NOT NULL DEFAULT 'Email';
                ALTER TABLE "PhoneOtpCodes" ADD COLUMN IF NOT EXISTS "CreatedAtUnix" bigint NOT NULL DEFAULT 0;
                ALTER TABLE "PhoneOtpCodes" ADD COLUMN IF NOT EXISTS "ExpiresAtUnix" bigint NOT NULL DEFAULT 0;
                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM information_schema.columns
                        WHERE table_name = 'PhoneOtpCodes' AND column_name = 'PhoneNumber'
                    ) THEN
                        ALTER TABLE "PhoneOtpCodes" ALTER COLUMN "PhoneNumber" SET DEFAULT '';
                        ALTER TABLE "PhoneOtpCodes" ALTER COLUMN "PhoneNumber" DROP NOT NULL;
                    END IF;
                END $$;
                UPDATE "PhoneOtpCodes"
                SET "CreatedAtUnix" = COALESCE(NULLIF("CreatedAtUnix", 0), EXTRACT(EPOCH FROM "CreatedAt")::bigint),
                    "ExpiresAtUnix" = COALESCE(NULLIF("ExpiresAtUnix", 0), EXTRACT(EPOCH FROM "ExpiresAt")::bigint);
                CREATE INDEX IF NOT EXISTS "IX_PhoneOtpCodes_TargetEmail_Purpose" ON "PhoneOtpCodes" ("TargetEmail", "Purpose");
                DROP TABLE IF EXISTS "TelegramBotStates", "TelegramUserGuards", "TelegramLinks";
                """);
        }

        // Seed initial data if database is empty
        await DataSeeder.SeedAsync(db, logger);
        await DataSeeder.EnsureStaffInvitesSeededAsync(db, logger);

        // Idempotently ensure every unlinked trainer has an employee Trainer account
        if (db.Database.IsRelational())
        {
            var trainerEmails = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Alex Johnson"] = "alex@gym.com",
                ["Marcus Vance"] = "marcus@gym.com",
                ["Daniel Miller"] = "daniel@gym.com",
                ["Dmitry Sokolov"] = "dmitry@gym.com",
                ["Viktor Stone"] = "viktor@gym.com"
            };

            var unlinkedTrainers = await db.Trainers
                .Where(t => t.UserId == null)
                .ToListAsync();

            if (unlinkedTrainers.Count > 0)
            {
                var defaultTrainerHash = BCrypt.Net.BCrypt.HashPassword("Trainer123!");
                foreach (var trainer in unlinkedTrainers)
                {
                    if (!trainerEmails.TryGetValue(trainer.Name.Trim(), out var targetEmail))
                    {
                        continue;
                    }

                    var existingUser = await db.Users
                        .FirstOrDefaultAsync(u => u.Email.ToLower() == targetEmail.ToLower());

                    if (existingUser == null)
                    {
                        existingUser = new User
                        {
                            Name = trainer.Name.Trim(),
                            Email = targetEmail,
                            IsEmailVerified = true,
                            IsRegistrationCompleted = true,
                            TwoFactorEnabled = false,
                            PasswordHash = defaultTrainerHash,
                            Role = UserRole.Trainer,
                            Balance = 0m,
                            CreatedAt = DateTime.UtcNow
                        };
                        db.Users.Add(existingUser);
                        await db.SaveChangesAsync();
                    }

                    if (existingUser.Role == UserRole.Trainer)
                    {
                        trainer.UserId = existingUser.Id;
                    }
                }

                await db.SaveChangesAsync();
            }
        }
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Could not run database migration/seed on startup (database might not be ready yet).");
    }
}

app.Run();
