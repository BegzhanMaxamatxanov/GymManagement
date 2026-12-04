using GymManagementApi.Models;

namespace GymManagementApi.Services;

public static class BookingMessages
{
    /// <summary>Human readable "dd.MM.yyyy в HH:mm".</summary>
    public static string When(SessionBooking booking) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{booking.SessionDate:dd.MM.yyyy} в {booking.TimeSlot:HH\\:mm}");

    public static void AppendNote(SessionBooking booking, string note) =>
        booking.Notes = string.IsNullOrWhiteSpace(booking.Notes) ? note : $"{booking.Notes} | {note}";
}
