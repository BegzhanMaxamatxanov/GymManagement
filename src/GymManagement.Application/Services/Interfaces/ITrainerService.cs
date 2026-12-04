using GymManagementApi.DTOs;
using GymManagementApi.Services;

namespace GymManagementApi.Services.Interfaces;

public interface ITrainerService
{
    Task<IEnumerable<TrainerDto>> GetAllAsync(CurrentUser? caller, bool includeArchived);
    Task<ServiceResult<TrainerDto>> GetByIdAsync(int id, CurrentUser? caller);
    Task<ServiceResult<TrainerDto>> CreateAsync(CreateTrainerDto dto, CurrentUser caller);
    Task<ServiceResult<TrainerDto>> UpdateAsync(int id, UpdateTrainerDto dto, CurrentUser caller);
    Task<ServiceResult<TrainerDto>> UpdateOwnProfileAsync(CurrentUser caller, UpdateTrainerProfileDto dto);

    /// <summary>Hides a coach from the club without losing history.</summary>
    Task<ServiceResult> ArchiveAsync(int id, CurrentUser caller);

    Task<ServiceResult<TrainerDto>> RestoreAsync(int id, CurrentUser caller);
    Task<ServiceResult<List<ClientDto>>> GetOwnClientsAsync(CurrentUser caller);
}
