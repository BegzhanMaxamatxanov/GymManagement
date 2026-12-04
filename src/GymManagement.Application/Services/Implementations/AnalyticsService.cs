using System.Globalization;
using System.Text;
using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services;
using GymManagementApi.Services.Interfaces;

namespace GymManagementApi.Services.Implementations;

/// <inheritdoc />
public class AnalyticsService : IAnalyticsService
{
    private const string DateFormat = "yyyy-MM-dd";
    private const int MaxRangeDays = 731;

    private readonly IUserRepository _users;
    private readonly IMembershipRepository _memberships;
    private readonly ICheckInRepository _checkIns;
    private readonly IWorkoutPlanRepository _plans;
    private readonly IExerciseRepository _exercises;
    private readonly ITrainerRepository _trainers;
    private readonly IBookingRepository _bookings;
    private readonly IPaymentRepository _payments;
    private readonly IClubClock _clock;

    public AnalyticsService(IUserRepository users, IMembershipRepository memberships, ICheckInRepository checkIns,
        IWorkoutPlanRepository plans, IExerciseRepository exercises, ITrainerRepository trainers,
        IBookingRepository bookings, IPaymentRepository payments, IClubClock clock)
    {
        _users = users;
        _memberships = memberships;
        _checkIns = checkIns;
        _plans = plans;
        _exercises = exercises;
        _trainers = trainers;
        _bookings = bookings;
        _payments = payments;
        _clock = clock;
    }

    public async Task<AnalyticsSummaryDto> GetSummaryAsync()
    {
        var now = _clock.UtcNow;
        await _memberships.AutoExpireAsync(null, now);
        var topByBookings = await _bookings.GetTopTrainerByBookingsAsync();
        var topByPlans = await _trainers.GetTopTrainerByWorkoutPlansAsync();

        return new AnalyticsSummaryDto
        {
            TotalMembers = await _users.CountByRoleAsync(UserRole.User),
            ActiveMemberships = await _memberships.CountActiveAsync(now),
            ExpiredMemberships = await _memberships.CountExpiredAsync(now),
            TodayCheckIns = await _checkIns.CountGrantedSinceAsync(_clock.ToUtc(_clock.Today, TimeOnly.MinValue)),
            TotalWorkoutPlans = await _plans.CountAsync(),
            TotalExercises = await _exercises.CountAsync(),
            TopTrainerName = topByBookings?.TrainerName ?? topByPlans?.TrainerName ?? "Нет данных",
            TopTrainerPlansCount = topByPlans?.PlansCount ?? 0,
            TotalBookings = await _bookings.CountAsync(),
            PendingBookings = await _bookings.CountPendingAsync(),
            TodayBookings = await _bookings.CountActiveByDateAsync(_clock.Today),
            TotalRevenue = await _payments.GetNetRevenueAsync(),
            TopTrainerBookingsCount = topByBookings?.BookingsCount ?? 0
        };
    }

    public async Task<ServiceResult<RevenueReportDto>> GetRevenueAsync(string? from, string? to)
    {
        var range = ParseRange(from, to);
        if (!range.IsSuccess) return range.As<RevenueReportDto>();
        var (start, end) = range.Data;
        var payments = await LoadAsync(start, end);

        return ServiceResult<RevenueReportDto>.Success(new RevenueReportDto(
            Format(start),
            Format(end),
            payments.Sum(p => p.Amount),
            payments.Where(p => p.Amount > 0 && p.Method == PaymentMethod.Wallet).Sum(p => p.Amount),
            payments.Where(p => p.Amount > 0 && p.Method == PaymentMethod.Reception).Sum(p => p.Amount),
            -payments.Where(p => p.Amount < 0).Sum(p => p.Amount),
            payments.Count));
    }

    public async Task<ServiceResult<CsvFile>> ExportRevenueAsync(string? from, string? to)
    {
        var range = ParseRange(from, to);
        if (!range.IsSuccess) return range.As<CsvFile>();
        var (start, end) = range.Data;

        var csv = new StringBuilder("Дата (UTC),Клиент,Email,Сумма,Способ,Описание\r\n");
        foreach (var p in await LoadAsync(start, end))
        {
            csv.AppendJoin(',',
                p.CreatedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                Cell(p.User?.Name),
                Cell(p.User?.Email),
                p.Amount.ToString("0.00", CultureInfo.InvariantCulture),
                p.Method.ToString(),
                Cell(p.Description));
            csv.Append("\r\n");
        }

        // The byte order mark makes spreadsheet applications read Cyrillic correctly.
        var content = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
        return ServiceResult<CsvFile>.Success(new CsvFile($"revenue_{Format(start)}_{Format(end)}.csv", content));
    }

    private Task<List<Payment>> LoadAsync(DateOnly start, DateOnly end) =>
        _payments.GetRangeAsync(_clock.ToUtc(start, TimeOnly.MinValue), _clock.ToUtc(end.AddDays(1), TimeOnly.MinValue));

    private ServiceResult<(DateOnly From, DateOnly To)> ParseRange(string? from, string? to)
    {
        var today = _clock.Today;
        var start = new DateOnly(today.Year, today.Month, 1);
        var end = today;
        if (!string.IsNullOrWhiteSpace(from) && !TryDate(from, out start)) return BadRange("Некорректная начальная дата.");
        if (!string.IsNullOrWhiteSpace(to) && !TryDate(to, out end)) return BadRange("Некорректная конечная дата.");
        if (end < start || end.DayNumber - start.DayNumber > MaxRangeDays || end.Year > 9000)
        {
            return BadRange("Некорректный период (не более двух лет).");
        }
        return ServiceResult<(DateOnly, DateOnly)>.Success((start, end));
    }

    private static ServiceResult<(DateOnly, DateOnly)> BadRange(string message) =>
        ServiceResult<(DateOnly, DateOnly)>.Failure(message);

    private static bool TryDate(string text, out DateOnly date) =>
        DateOnly.TryParseExact(text.Trim(), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    private static string Format(DateOnly date) => date.ToString(DateFormat, CultureInfo.InvariantCulture);

    /// <summary>Quotes a CSV cell and neutralizes spreadsheet formulas.</summary>
    private static string Cell(string? value)
    {
        var text = value ?? string.Empty;
        if (text.Length > 0 && text[0] is '=' or '+' or '-' or '@' or '\t' or '\r') text = "'" + text;
        return $"\"{text.Replace("\"", "\"\"")}\"";
    }
}
