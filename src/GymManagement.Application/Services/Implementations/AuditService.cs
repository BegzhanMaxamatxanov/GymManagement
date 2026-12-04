using GymManagementApi.Common;
using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services;
using GymManagementApi.Services.Interfaces;

namespace GymManagementApi.Services.Implementations;

public class AuditService : IAuditService
{
    private readonly IAuditRepository _repository;
    private readonly IClubClock _clock;

    public AuditService(IAuditRepository repository, IClubClock clock)
    {
        _repository = repository;
        _clock = clock;
    }

    public Task StageAsync(int? actorUserId, string action, string targetType, int? targetId, string details = "") =>
        _repository.AddAsync(new AuditEntry
        {
            ActorUserId = actorUserId,
            Action = action,
            TargetType = targetType,
            TargetId = targetId,
            Details = details.Length > 500 ? details[..500] : details,
            CreatedAt = _clock.UtcNow
        });

    public async Task<PagedList<AuditEntryDto>> GetPageAsync(PagedQuery page) =>
        (await _repository.GetPageAsync(page)).Map(a =>
            new AuditEntryDto(a.Id, a.ActorUserId, a.Action, a.TargetType, a.TargetId, a.Details, a.CreatedAt));
}
