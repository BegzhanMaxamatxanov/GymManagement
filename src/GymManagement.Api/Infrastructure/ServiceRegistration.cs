using DnsClient;
using FluentValidation;
using GymManagementApi.Options;
using GymManagementApi.Repositories.Implementations;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services;
using GymManagementApi.Services.Implementations;
using GymManagementApi.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GymManagementApi.Infrastructure;

public static class ServiceRegistration
{
    public static void AddClubServices(this WebApplicationBuilder builder)
    {
        var services = builder.Services;

        // Resolved lazily so that hosts which override configuration (tests) take effect.
        services.AddDbContext<AppDbContext>((provider, options) =>
            options.UseNpgsql(provider.GetRequiredService<IConfiguration>().GetConnectionString("DefaultConnection")));

        services.AddOptions<ClubOptions>()
            .BindConfiguration(ClubOptions.SectionName)
            .Validate(o => o.OpenHour is >= 0 and < 24 && o.CloseHour > o.OpenHour && o.CloseHour <= 24, "Club opening hours are invalid.")
            .Validate(o => TimeZoneInfo.TryFindSystemTimeZoneById(o.TimeZoneId, out _), "Club:TimeZoneId is unknown.")
            .ValidateOnStart();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IClubClock, ClubClock>();
        services.AddSingleton<ILookupClient>(_ => new LookupClient(new LookupClientOptions
        {
            Timeout = TimeSpan.FromSeconds(3),
            Retries = 1,
            UseCache = true
        }));

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ITrainerRepository, TrainerRepository>();
        services.AddScoped<IExerciseRepository, ExerciseRepository>();
        services.AddScoped<IMembershipRepository, MembershipRepository>();
        services.AddScoped<IMembershipPlanRepository, MembershipPlanRepository>();
        services.AddScoped<ISpecializationRepository, SpecializationRepository>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<IWorkoutPlanRepository, WorkoutPlanRepository>();
        services.AddScoped<ICheckInRepository, CheckInRepository>();
        services.AddScoped<IWalletRepository, WalletRepository>();
        services.AddScoped<IBookingRepository, BookingRepository>();
        services.AddScoped<IStaffInviteRepository, StaffInviteRepository>();
        services.AddScoped<IEmailOtpRepository, EmailOtpRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IAuditRepository, AuditRepository>();
        services.AddScoped<IProgressRepository, ProgressRepository>();

        services.AddSingleton<IEmailVerificationService, EmailVerificationService>();
        // Without SMTP, Development prints messages to the log; elsewhere sending fails loudly.
        if (builder.Environment.IsDevelopment() && !SmtpEmailSender.IsConfigured(builder.Configuration))
        {
            services.AddSingleton<IEmailSender, LoggingEmailSender>();
        }
        else
        {
            services.AddSingleton<IEmailSender, SmtpEmailSender>();
        }

        services.AddSingleton<IMediaStorage, LocalMediaStorage>();
        services.AddScoped<IMediaCleanup, MediaCleanup>();
        services.AddScoped<IJwtService, JwtService>();
        services.AddScoped<IOtpService, OtpService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IRegistrationService, RegistrationService>();
        services.AddScoped<IAccountCleanupService, AccountCleanupService>();
        services.AddScoped<IUserAdminService, UserAdminService>();
        services.AddScoped<ITrainerService, TrainerService>();
        services.AddScoped<IExerciseService, ExerciseService>();
        services.AddScoped<IMembershipLedger, MembershipLedger>();
        services.AddScoped<IMembershipService, MembershipService>();
        services.AddScoped<ITariffService, TariffService>();
        services.AddScoped<ISpecializationService, SpecializationService>();
        services.AddScoped<IWorkoutPlanService, WorkoutPlanService>();
        services.AddScoped<ICheckInService, CheckInService>();
        services.AddScoped<IWalletService, WalletService>();
        services.AddScoped<IAnalyticsService, AnalyticsService>();
        services.AddScoped<IBookingCancellation, BookingCancellation>();
        services.AddScoped<IBookingService, BookingService>();
        services.AddScoped<IProgressService, ProgressService>();

        services.AddValidatorsFromAssemblyContaining<GymManagementApi.Validators.StartRegisterValidator>();
    }
}
