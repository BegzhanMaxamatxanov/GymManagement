using GymManagementApi.Models;

namespace GymManagementApi.Repositories.Interfaces;

public interface ISpecializationRepository
{
    Task<List<Specialization>> GetAllAsync();
    Task<Specialization?> GetByIdAsync(int id);
    /// <summary>Case-insensitive lookup.</summary>
    Task<Specialization?> FindByNameAsync(string name);
    Task AddAsync(Specialization specialization);
    void Remove(Specialization specialization);
    Task SaveChangesAsync();
}
