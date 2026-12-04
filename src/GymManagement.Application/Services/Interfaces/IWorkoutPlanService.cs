using GymManagementApi.DTOs;
using GymManagementApi.Services;

namespace GymManagementApi.Services.Interfaces;

public interface IWorkoutPlanService
{
    /// <summary>Administrators see every plan, coaches their own, clients the ones assigned to them.</summary>
    Task<List<WorkoutPlanDto>> GetAllAsync(CurrentUser caller);

    Task<ServiceResult<WorkoutPlanDto>> GetByIdAsync(int id, CurrentUser caller);
    Task<ServiceResult<WorkoutPlanDto>> CreateAsync(CreateWorkoutPlanDto dto, CurrentUser caller);
    Task<ServiceResult<WorkoutPlanDto>> UpdateAsync(int id, UpdateWorkoutPlanDto dto, CurrentUser caller);
    Task<ServiceResult> DeleteAsync(int id, CurrentUser caller);
    Task<ServiceResult<List<PlanAssigneeDto>>> GetAssigneesAsync(int planId, CurrentUser caller);
    Task<ServiceResult> AssignAsync(int planId, int userId, CurrentUser caller);
    Task<ServiceResult> UnassignAsync(int planId, int userId, CurrentUser caller);
}
