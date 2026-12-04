using GymManagementApi.Common;
using GymManagementApi.DTOs;
using GymManagementApi.Services;

namespace GymManagementApi.Services.Interfaces;

public interface IExerciseService
{
    Task<PagedList<ExerciseDto>> GetPageAsync(string? muscleGroup, string? search, PagedQuery page);
    Task<ServiceResult<ExerciseDto>> GetByIdAsync(int id);
    Task<ServiceResult<ExerciseDto>> CreateAsync(CreateExerciseDto dto);
    Task<ServiceResult<ExerciseDto>> UpdateAsync(int id, UpdateExerciseDto dto);
    Task<ServiceResult<ExerciseDto>> UpdateMediaAsync(int id, UpdateExerciseMediaDto dto);
    Task<ServiceResult> DeleteAsync(int id);
}
