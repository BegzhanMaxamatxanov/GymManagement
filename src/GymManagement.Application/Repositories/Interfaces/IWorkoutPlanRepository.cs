using GymManagementApi.Models;

namespace GymManagementApi.Repositories.Interfaces;

public interface IWorkoutPlanRepository
{
    /// <summary>Plans filtered by owning coach and/or assigned client; no filter returns every plan.</summary>
    Task<List<WorkoutPlan>> GetAllAsync(int? trainerId = null, int? assignedUserId = null);

    Task<WorkoutPlan?> GetByIdAsync(int id);
    Task<WorkoutPlan?> GetByIdForUpdateAsync(int id);
    Task<List<WorkoutPlanAssignment>> GetAssignmentsAsync(int planId);
    Task<WorkoutPlanAssignment?> GetAssignmentAsync(int planId, int userId);
    Task AddAssignmentAsync(WorkoutPlanAssignment assignment);
    void RemoveAssignment(WorkoutPlanAssignment assignment);
    Task AddAsync(WorkoutPlan plan);
    Task DeleteAsync(WorkoutPlan plan);
    Task<int> CountAsync();
    Task SaveChangesAsync();
}
