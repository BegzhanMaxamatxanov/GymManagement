namespace GymManagementApi.DTOs;

public record NotificationDto(int Id, string Title, string Message, DateTime CreatedAt, bool IsRead);

public record NotificationFeedDto(int Unread, IReadOnlyList<NotificationDto> Items);

public record AuditEntryDto(int Id, int? ActorUserId, string Action, string TargetType, int? TargetId, string Details, DateTime CreatedAt);

public record TariffDto(string Type, string Name, int DurationMonths, decimal Price, bool IsActive);

public class UpdateTariffDto
{
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public bool IsActive { get; set; } = true;
}

public record ClubInfoDto(
    string CurrencySymbol,
    string TimeZoneId,
    string Today,
    int OpenHour,
    int CloseHour,
    int BookingHorizonDays,
    int CancellationCutoffHours,
    int FreezeDays,
    IReadOnlyList<string> TimeSlots);

public record GymLoadDto(int VisitsLastTwoHours, int VisitsToday);

public record GatePassDto(string Code, DateTime ExpiresAt);

public record ProgressDto(IReadOnlyList<string> WorkoutDates, IReadOnlyDictionary<string, decimal> Records);

public class SetRecordDto
{
    /// <summary>Weight in kilograms; null removes the record.</summary>
    public decimal? WeightKg { get; set; }
}

public record PlanAssigneeDto(int UserId, string Name, string Email, DateTime AssignedAt);

public record ClientDto(int Id, string Name, string Email, string? PhoneNumber);

public record RevenueReportDto(
    string From,
    string To,
    decimal Total,
    decimal WalletSales,
    decimal ReceptionSales,
    decimal Refunds,
    int PaymentsCount);
