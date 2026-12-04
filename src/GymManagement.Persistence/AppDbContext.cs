using GymManagementApi.Models;
using Microsoft.EntityFrameworkCore;

namespace GymManagementApi;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Trainer> Trainers => Set<Trainer>();
    public DbSet<Exercise> Exercises => Set<Exercise>();
    public DbSet<WorkoutPlan> WorkoutPlans => Set<WorkoutPlan>();
    public DbSet<WorkoutExercise> WorkoutExercises => Set<WorkoutExercise>();
    public DbSet<Membership> Memberships => Set<Membership>();
    public DbSet<CheckIn> CheckIns => Set<CheckIn>();
    public DbSet<WalletTransaction> WalletTransactions => Set<WalletTransaction>();
    public DbSet<SessionBooking> SessionBookings => Set<SessionBooking>();
    public DbSet<StaffInvite> StaffInvites => Set<StaffInvite>();
    public DbSet<PhoneOtp> PhoneOtpCodes => Set<PhoneOtp>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasIndex(u => u.Email).IsUnique();
            entity.HasIndex(u => u.PhoneNumber).IsUnique();
            entity.HasIndex(u => u.RegistrationToken);
            entity.Property(u => u.Role).HasConversion<string>();
            entity.Property(u => u.Balance).HasPrecision(10, 2);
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

        modelBuilder.Entity<Membership>(entity =>
        {
            entity.Property(m => m.Type).HasConversion<string>();
            entity.Property(m => m.Status).HasConversion<string>();
        });

        modelBuilder.Entity<CheckIn>(entity =>
        {
            entity.HasOne(c => c.User)
                .WithMany(u => u.CheckIns)
                .HasForeignKey(c => c.UserId);
        });

        modelBuilder.Entity<WalletTransaction>(entity =>
        {
            entity.Property(w => w.Amount).HasPrecision(10, 2);

            entity.HasOne(w => w.User)
                .WithMany(u => u.WalletTransactions)
                .HasForeignKey(w => w.UserId);
        });

        modelBuilder.Entity<SessionBooking>(entity =>
        {
            entity.Property(b => b.Status).HasConversion<string>();
            entity.HasIndex(b => new { b.TrainerId, b.SessionDate });
            entity.HasIndex(b => b.UserId);

            entity.HasOne(b => b.User)
                .WithMany(u => u.SessionBookings)
                .HasForeignKey(b => b.UserId);

            entity.HasOne(b => b.Trainer)
                .WithMany(t => t.SessionBookings)
                .HasForeignKey(b => b.TrainerId);
        });

        modelBuilder.Entity<StaffInvite>(entity =>
        {
            entity.HasIndex(i => i.Code).IsUnique();
            entity.Property(i => i.Role).HasConversion<string>();
        });

        modelBuilder.Entity<PhoneOtp>(entity =>
        {
            entity.HasIndex(o => o.ChallengeToken).IsUnique();
            entity.HasIndex(o => new { o.TargetEmail, o.Purpose });
            entity.Property(o => o.Purpose).HasConversion<string>();
        });
    }
}
