using GymManagementApi.Services;
using GymManagementApi.Common;
using GymManagementApi.DTOs;

namespace GymManagementApi.Services.Interfaces;

public interface IMembershipService
{
    Task<PagedList<MembershipDto>> GetPageAsync(CurrentUser caller, PagedQuery page);
    Task<ServiceResult<MembershipDto>> GetByIdAsync(int id, CurrentUser caller);
    Task<ServiceResult<MembershipDto>> CreateAsync(CreateMembershipDto dto, CurrentUser caller);
    Task<ServiceResult<MembershipDto>> UpdateAsync(int id, UpdateMembershipDto dto, CurrentUser caller);

    /// <summary>Cancels a pass and returns the unused share of its price to the client's wallet.</summary>
    Task<ServiceResult> CancelAsync(int id, CurrentUser caller);

    Task<ServiceResult<MembershipDto>> FreezeAsync(int id, CurrentUser caller);
    Task<ServiceResult<MembershipDto>> UnfreezeAsync(int id, CurrentUser caller);
}
