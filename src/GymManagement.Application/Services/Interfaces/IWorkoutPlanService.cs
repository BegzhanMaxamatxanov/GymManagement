using GymManagementApi.DTOs;

namespace GymManagementApi.Services.Interfaces;

public interface IWorkoutPlanService
{
    Task<IEnumerable<WorkoutPlanDto>> GetAllAsync();
    Task<ServiceResult<WorkoutPlanDto>> GetByIdAsync(int id);
    Task<ServiceResult<WorkoutPlanDto>> CreateAsync(CreateWorkoutPlanDto dto, int currentUserId, string currentUserRole);
    Task<ServiceResult<WorkoutPlanDto>> UpdateAsync(int id, UpdateWorkoutPlanDto dto, int currentUserId, string currentUserRole);
    Task<ServiceResult> DeleteAsync(int id, int currentUserId, string currentUserRole);
}
