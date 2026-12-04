using GymManagementApi.Common;
using GymManagementApi.DTOs;
using GymManagementApi.Services;

namespace GymManagementApi.Services.Interfaces;

/// <summary>Raw list filters as received from the query string.</summary>
public sealed record BookingQuery(string? Status = null, int? TrainerId = null, string? Date = null, string? Search = null);

public interface IBookingService
{
    Task<PagedList<BookingDto>> GetPageAsync(CurrentUser caller, BookingQuery query, PagedQuery page);
    Task<List<string>> GetBookedSlotsAsync(int trainerId, string sessionDate);
    Task<ServiceResult<BookingDto>> CreateAsync(CreateBookingDto dto, CurrentUser caller);
    Task<ServiceResult<BookingDto>> UpdateStatusAsync(int id, UpdateBookingStatusDto dto, CurrentUser caller);
    Task<ServiceResult<BookingDto>> RescheduleAsync(int id, RescheduleBookingDto dto, CurrentUser caller);
    Task<ServiceResult> DeleteAsync(int id, CurrentUser caller);
}
