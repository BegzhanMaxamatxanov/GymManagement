using GymManagementApi.Models;

namespace GymManagementApi.Repositories.Interfaces;

public interface ITrainerRepository
{
    Task<List<Trainer>> GetAllAsync(bool includeArchived = false);
    Task<Trainer?> GetByIdAsync(int id);
    Task<Trainer?> GetByIdTrackingAsync(int id);

    /// <summary>The coach card explicitly linked to an account. Names are never used for matching.</summary>
    Task<Trainer?> GetByUserIdAsync(int userId);

    Task<Trainer?> GetByUserIdTrackingAsync(int userId);
    Task AddAsync(Trainer trainer);
    Task<(string TrainerName, int PlansCount)?> GetTopTrainerByWorkoutPlansAsync();
    Task SaveChangesAsync();
}
