using GymManagementApi.DTOs;

namespace GymManagementApi.Services.Interfaces;

public interface IBookingService
{
    Task<IEnumerable<BookingDto>> GetAllAsync(
        int currentUserId,
        string currentUserRole,
        string? status = null,
        int? trainerId = null,
        string? date = null,
        string? search = null,
        string? scope = null);

    Task<List<string>> GetBookedSlotsAsync(int trainerId, string sessionDate);
    Task<ServiceResult<BookingDto>> CreateAsync(CreateBookingDto dto, int currentUserId, string currentUserRole);
    Task<ServiceResult<BookingDto>> UpdateStatusAsync(int id, UpdateBookingStatusDto dto, int currentUserId, string currentUserRole);
    Task<ServiceResult<BookingDto>> RescheduleAsync(int id, RescheduleBookingDto dto, int currentUserId, string currentUserRole);
    Task<ServiceResult> DeleteAsync(int id, int currentUserId, string currentUserRole);
}
