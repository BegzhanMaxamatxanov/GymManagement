using GymManagementApi.Services;

namespace GymManagementApi.Services.Interfaces;

public interface IAccountCleanupService
{
    /// <summary>
    /// Deletes an account by erasing personal data while keeping financial and training history.
    /// Remaining passes are cancelled with a refund and future sessions are cancelled.
    /// </summary>
    Task<ServiceResult> AnonymizeAsync(int userId, int actorUserId);
}
