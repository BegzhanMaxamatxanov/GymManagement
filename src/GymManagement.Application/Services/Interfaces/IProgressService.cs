using GymManagementApi.DTOs;
using GymManagementApi.Services;

namespace GymManagementApi.Services.Interfaces;

public interface IProgressService
{
    Task<ProgressDto> GetAsync(int userId);

    /// <summary>Marks today (club time) as a workout day; repeating it has no effect.</summary>
    Task<ProgressDto> MarkTodayAsync(int userId);

    Task<ServiceResult<ProgressDto>> SetRecordAsync(int userId, string lift, SetRecordDto dto);
}
