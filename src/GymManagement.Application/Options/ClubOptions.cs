namespace GymManagementApi.Options;

/// <summary>Business rules of a particular club (configuration section <c>Club</c>).</summary>
public class ClubOptions
{
    public const string SectionName = "Club";

    public string TimeZoneId { get; set; } = "Asia/Almaty";
    public string CurrencySymbol { get; set; } = "$";
    public int OpenHour { get; set; } = 6;
    public int CloseHour { get; set; } = 23;
    public int BookingHorizonDays { get; set; } = 30;

    /// <summary>Clients may cancel or move a session only this long before it starts.</summary>
    public int CancellationCutoffHours { get; set; } = 2;

    public int FreezeDays { get; set; } = 14;
    public int GatePassLifetimeSeconds { get; set; } = 120;

    /// <summary>A second entry within this window is refused (anti pass-back).</summary>
    public int AntiPassbackMinutes { get; set; } = 5;
}
