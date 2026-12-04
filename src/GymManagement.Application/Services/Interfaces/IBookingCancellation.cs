namespace GymManagementApi.Services.Interfaces;

/// <summary>Cancels future sessions when an account stops being able to attend or hold them.</summary>
public interface IBookingCancellation
{
    /// <summary>Stages cancellations and notifications; the caller saves changes.</summary>
    /// <returns>The number of cancelled sessions.</returns>
    Task<int> CancelUpcomingAsync(int? clientId, int? trainerId, string reason);
}
