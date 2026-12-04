using GymManagementApi.Models;
using Microsoft.EntityFrameworkCore;

namespace GymManagementApi;

public class AppDbContext : DbContext
{
    private const string ActiveBookingFilter = "\"Status\" IN ('Pending', 'Confirmed')";

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Trainer> Trainers => Set<Trainer>();
    public DbSet<Specialization> Specializations => Set<Specialization>();
    public DbSet<Exercise> Exercises => Set<Exercise>();
    public DbSet<WorkoutPlan> WorkoutPlans => Set<WorkoutPlan>();
    public DbSet<WorkoutExercise> WorkoutExercises => Set<WorkoutExercise>();
    public DbSet<WorkoutPlanAssignment> WorkoutPlanAssignments => Set<WorkoutPlanAssignment>();
    public DbSet<WorkoutLog> WorkoutLogs => Set<WorkoutLog>();
    public DbSet<PersonalRecord> PersonalRecords => Set<PersonalRecord>();
    public DbSet<Membership> Memberships => Set<Membership>();
    public DbSet<MembershipPlan> MembershipPlans => Set<MembershipPlan>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<CheckIn> CheckIns => Set<CheckIn>();
    public DbSet<WalletTransaction> WalletTransactions => Set<WalletTransaction>();
    public DbSet<SessionBooking> SessionBookings => Set<SessionBooking>();
    public DbSet<StaffInvite> StaffInvites => Set<StaffInvite>();
    public DbSet<EmailOtp> EmailOtps => Set<EmailOtp>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<decimal>().HavePrecision(10, 2);
        configurationBuilder.Properties<UserRole>().HaveConversion<string>();
        configurationBuilder.Properties<BookingStatus>().HaveConversion<string>();
        configurationBuilder.Properties<MembershipType>().HaveConversion<string>();
        configurationBuilder.Properties<MembershipStatus>().HaveConversion<string>();
        configurationBuilder.Properties<OtpPurpose>().HaveConversion<string>();
        configurationBuilder.Properties<TrainerApprovalStatus>().HaveConversion<string>();
        configurationBuilder.Properties<CheckInStatus>().HaveConversion<string>();
        configurationBuilder.Properties<WalletTransactionType>().HaveConversion<string>();
        configurationBuilder.Properties<PaymentMethod>().HaveConversion<string>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasIndex(u => u.Email).IsUnique();
            entity.HasIndex(u => u.PhoneNumber).IsUnique();
            entity.HasIndex(u => u.RegistrationToken);
            entity.HasIndex(u => u.GatePassCode);
        });

        modelBuilder.Entity<Trainer>(entity =>
        {
            entity.HasIndex(t => t.UserId).IsUnique().HasFilter("\"UserId\" IS NOT NULL");
        });

        modelBuilder.Entity<WorkoutExercise>(entity =>
        {
            entity.HasKey(we => new { we.WorkoutPlanId, we.ExerciseId });

            entity.HasOne(we => we.WorkoutPlan)
                .WithMany(wp => wp.WorkoutExercises)
                .HasForeignKey(we => we.WorkoutPlanId);

            entity.HasOne(we => we.Exercise)
                .WithMany(e => e.WorkoutExercises)
                .HasForeignKey(we => we.ExerciseId);
        });

        modelBuilder.Entity<WorkoutPlanAssignment>(entity =>
        {
            entity.HasKey(a => new { a.WorkoutPlanId, a.UserId });
            entity.HasIndex(a => a.UserId);
        });

        modelBuilder.Entity<WorkoutLog>(entity =>
        {
            entity.HasIndex(l => new { l.UserId, l.Date }).IsUnique();
        });

        modelBuilder.Entity<PersonalRecord>(entity =>
        {
            entity.HasKey(r => new { r.UserId, r.Lift });
        });

        modelBuilder.Entity<Specialization>(entity =>
        {
            entity.Property(s => s.Name).HasMaxLength(100);
            entity.HasIndex(s => s.Name).IsUnique();
        });

        modelBuilder.Entity<MembershipPlan>(entity =>
        {
            entity.HasIndex(p => p.Type).IsUnique();
        });

        modelBuilder.Entity<Payment>(entity =>
        {
            entity.HasIndex(p => p.CreatedAt);
            entity.HasIndex(p => p.UserId);
        });

        modelBuilder.Entity<CheckIn>(entity =>
        {
            entity.HasOne(c => c.User)
                .WithMany(u => u.CheckIns)
                .HasForeignKey(c => c.UserId);
            entity.HasIndex(c => c.CheckInTime);
        });

        modelBuilder.Entity<WalletTransaction>(entity =>
        {
            entity.HasOne(w => w.User)
                .WithMany(u => u.WalletTransactions)
                .HasForeignKey(w => w.UserId);
        });

        modelBuilder.Entity<SessionBooking>(entity =>
        {
            entity.HasIndex(b => new { b.TrainerId, b.SessionDate });
            entity.HasIndex(b => b.UserId);
            entity.HasIndex(b => new { b.TrainerId, b.SessionDate, b.TimeSlot }, "UX_SessionBookings_ActiveSlot")
                .IsUnique()
                .HasFilter(ActiveBookingFilter);
            entity.HasIndex(b => new { b.UserId, b.SessionDate, b.TimeSlot }, "UX_SessionBookings_UserSlot")
                .IsUnique()
                .HasFilter(ActiveBookingFilter);

            entity.HasOne(b => b.User)
                .WithMany(u => u.SessionBookings)
                .HasForeignKey(b => b.UserId);

            // Coaches are archived, never deleted, so booking history cannot be cascaded away.
            entity.HasOne(b => b.Trainer)
                .WithMany(t => t.SessionBookings)
                .HasForeignKey(b => b.TrainerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StaffInvite>(entity =>
        {
            entity.HasIndex(i => i.Code).IsUnique();
        });

        modelBuilder.Entity<EmailOtp>(entity =>
        {
            entity.ToTable("EmailOtpCodes");
            entity.HasIndex(o => o.ChallengeToken).IsUnique();
            entity.HasIndex(o => new { o.TargetEmail, o.Purpose, o.CreatedAt });
        });

        modelBuilder.Entity<Notification>(entity =>
        {
            entity.HasIndex(n => new { n.UserId, n.CreatedAt });
        });

        modelBuilder.Entity<AuditEntry>(entity =>
        {
            entity.HasIndex(a => a.CreatedAt);
        });
    }
}
