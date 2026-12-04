using GymManagementApi.DTOs;

namespace GymManagementApi.Services.Interfaces;

public interface ISpecializationService
{
    Task<List<SpecializationDto>> GetAllAsync();
    Task<ServiceResult<SpecializationDto>> CreateAsync(CreateSpecializationDto dto, int actorUserId);
    Task<ServiceResult> DeleteAsync(int id, int actorUserId);

    /// <summary>The stored spelling of a listed specialization, or null when it is not in the list.</summary>
    Task<string?> ResolveAsync(string? name);
}
