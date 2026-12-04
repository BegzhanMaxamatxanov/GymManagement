using GymManagementApi.Common;
using GymManagementApi.Models;

namespace GymManagementApi.Repositories.Interfaces;

public interface IExerciseRepository
{
    Task<PagedList<Exercise>> GetPageAsync(string? muscleGroup, string? search, PagedQuery page);
    Task<Exercise?> GetByIdAsync(int id);
    Task<Exercise?> GetByIdTrackingAsync(int id);
    Task<Exercise?> GetByIdWithWorkoutExercisesAsync(int id);
    Task<int> CountByIdsAsync(IEnumerable<int> ids);
    Task<bool> IsImageUsedAsync(string imageUrl);
    Task AddAsync(Exercise exercise);
    Task DeleteAsync(Exercise exercise);
    Task<int> CountAsync();
    Task SaveChangesAsync();
}
