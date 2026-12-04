using GymManagementApi.Models;

namespace GymManagementApi.Repositories.Interfaces;

public interface IProgressRepository
{
    Task<List<DateOnly>> GetWorkoutDatesAsync(int userId, DateOnly from);
    Task<bool> HasWorkoutOnAsync(int userId, DateOnly date);
    Task AddWorkoutAsync(WorkoutLog log);
    Task<List<PersonalRecord>> GetRecordsAsync(int userId);
    Task<PersonalRecord?> GetRecordAsync(int userId, string lift);
    Task AddRecordAsync(PersonalRecord record);
    void RemoveRecord(PersonalRecord record);
    Task SaveChangesAsync();
}
