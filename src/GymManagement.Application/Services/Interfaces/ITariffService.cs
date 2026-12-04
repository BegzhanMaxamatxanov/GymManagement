using GymManagementApi.Models;
using GymManagementApi.Services;
using GymManagementApi.DTOs;

namespace GymManagementApi.Services.Interfaces;

public interface ITariffService
{
    Task<List<TariffDto>> GetAllAsync(bool includeInactive);
    Task<ServiceResult<TariffDto>> UpdateAsync(MembershipType type, UpdateTariffDto dto, int actorUserId);
}
