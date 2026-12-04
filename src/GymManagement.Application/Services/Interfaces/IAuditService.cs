using GymManagementApi.Common;
using GymManagementApi.DTOs;

namespace GymManagementApi.Services.Interfaces;

public interface IAuditService
{
    /// <summary>Stages an audit entry; it is persisted together with the caller's changes.</summary>
    Task StageAsync(int? actorUserId, string action, string targetType, int? targetId, string details = "");

    Task<PagedList<AuditEntryDto>> GetPageAsync(PagedQuery page);
}
