using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services.Interfaces;

namespace GymManagementApi.Services.Implementations;

public class AnalyticsService : IAnalyticsService
{
    private readonly IUserRepository _userRepository;
    private readonly IMembershipRepository _membershipRepository;
    private readonly ICheckInRepository _checkInRepository;
    private readonly IWorkoutPlanRepository _workoutPlanRepository;
    private readonly IExerciseRepository _exerciseRepository;
    private readonly ITrainerRepository _trainerRepository;
    private readonly IBookingRepository _bookingRepository;
    private readonly IWalletRepository _walletRepository;

    public AnalyticsService(
        IUserRepository userRepository,
        IMembershipRepository membershipRepository,
        ICheckInRepository checkInRepository,
        IWorkoutPlanRepository workoutPlanRepository,
        IExerciseRepository exerciseRepository,
        ITrainerRepository trainerRepository,
        IBookingRepository bookingRepository,
        IWalletRepository walletRepository)
    {
        _userRepository = userRepository;
        _membershipRepository = membershipRepository;
        _checkInRepository = checkInRepository;
        _workoutPlanRepository = workoutPlanRepository;
        _exerciseRepository = exerciseRepository;
        _trainerRepository = trainerRepository;
        _bookingRepository = bookingRepository;
        _walletRepository = walletRepository;
    }

    public async Task<AnalyticsSummaryDto> GetSummaryAsync()
    {
        var now = DateTime.UtcNow;
        await _membershipRepository.AutoExpireAsync(null, now);
        var startOfToday = new DateTime(now.Year, now.Month, now.Day, 0, 0, 0, DateTimeKind.Utc);
        var todayDateStr = now.ToString("yyyy-MM-dd");

        var totalMembers = await _userRepository.CountByRoleAsync(UserRole.User);
        var activeMemberships = await _membershipRepository.CountActiveAsync(now);
        var expiredMemberships = await _membershipRepository.CountExpiredAsync(now);
        var todayCheckIns = await _checkInRepository.CountTodayGrantedAsync(startOfToday);
        var totalWorkoutPlans = await _workoutPlanRepository.CountAsync();
        var totalExercises = await _exerciseRepository.CountAsync();
        var totalBookings = await _bookingRepository.CountAsync();
        var pendingBookings = await _bookingRepository.CountPendingAsync();
        var todayBookings = await _bookingRepository.CountByDateAsync(todayDateStr);
        var totalRevenue = await _walletRepository.GetTotalSpentRevenueAsync();

        var topByBookings = await _bookingRepository.GetTopTrainerByBookingsAsync();
        var topByPlans = await _trainerRepository.GetTopTrainerByWorkoutPlansAsync();

        var topTrainerName = topByBookings?.TrainerName ?? topByPlans?.TrainerName ?? "Нет данных";

        return new AnalyticsSummaryDto
        {
            TotalMembers = totalMembers,
            ActiveMemberships = activeMemberships,
            ExpiredMemberships = expiredMemberships,
            TodayCheckIns = todayCheckIns,
            TotalWorkoutPlans = totalWorkoutPlans,
            TotalExercises = totalExercises,
            TopTrainerName = topTrainerName,
            TopTrainerPlansCount = topByPlans?.PlansCount ?? 0,
            TotalBookings = totalBookings,
            PendingBookings = pendingBookings,
            TodayBookings = todayBookings,
            TotalRevenue = totalRevenue,
            TopTrainerBookingsCount = topByBookings?.BookingsCount ?? 0
        };
    }
}
