using GymManagementApi.Common;
using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Services;

namespace GymManagementApi.Services.Interfaces;

/// <summary>Account management performed by administrators.</summary>
public interface IUserAdminService
{
    Task<PagedList<UserSummaryDto>> GetPageAsync(string? search, UserRole? role, PagedQuery page);
    Task<ServiceResult<UserSummaryDto>> ChangeRoleAsync(int userId, UserRole role, CurrentUser caller);
    Task<ServiceResult<UserSummaryDto>> ApproveTrainerAsync(int userId, CurrentUser caller);
    Task<ServiceResult<UserSummaryDto>> RejectTrainerAsync(int userId, CurrentUser caller);
    Task<ServiceResult<UserSummaryDto>> SetBlockedAsync(int userId, bool blocked, CurrentUser caller);
    Task<ServiceResult> DeleteAsync(int userId, CurrentUser caller);
    Task<IEnumerable<StaffInviteDto>> GetInvitesAsync();
    Task<ServiceResult<StaffInviteDto>> CreateInviteAsync(CreateStaffInviteDto dto, CurrentUser caller);
    Task<ServiceResult> DeleteInviteAsync(int id, CurrentUser caller);
}
