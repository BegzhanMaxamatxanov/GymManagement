using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Http;

namespace GymManagementApi.Services.Implementations;

/// <inheritdoc />
public class AccountCleanupService : IAccountCleanupService
{
    private readonly IUserRepository _users;
    private readonly ITrainerRepository _trainers;
    private readonly IMembershipLedger _ledger;
    private readonly IBookingCancellation _cancellation;
    private readonly IMediaCleanup _media;
    private readonly IAuditService _audit;
    private readonly IClubClock _clock;

    public AccountCleanupService(IUserRepository users, ITrainerRepository trainers, IMembershipLedger ledger,
        IBookingCancellation cancellation, IMediaCleanup media, IAuditService audit, IClubClock clock)
    {
        _users = users;
        _trainers = trainers;
        _ledger = ledger;
        _cancellation = cancellation;
        _media = media;
        _audit = audit;
        _clock = clock;
    }

    public async Task<ServiceResult> AnonymizeAsync(int userId, int actorUserId)
    {
        string? coachImage = null;
        var result = await _users.ExecuteInTransactionAsync(async () =>
        {
            var user = await _users.GetByIdForUpdateAsync(userId);
            if (user == null || user.DeletedAt != null)
            {
                return ServiceResult.Failure("Пользователь не найден.", StatusCodes.Status404NotFound);
            }

            await _ledger.CancelAllAsync(user, actorUserId);
            await _cancellation.CancelUpcomingAsync(user.Id, null, "аккаунт клиента удалён");

            var card = await _trainers.GetByUserIdTrackingAsync(user.Id);
            if (card != null)
            {
                await _cancellation.CancelUpcomingAsync(null, card.Id, "тренер больше не работает в клубе");
                coachImage = card.ImageUrl;
                card.IsArchived = true;
                card.UserId = null;
                card.Name = "Бывший тренер";
                card.Bio = string.Empty;
                card.ImageUrl = string.Empty;
            }

            await _audit.StageAsync(actorUserId, "account.deleted", "User", user.Id, $"balance left: {user.Balance:0.##}");
            user.Name = "Удалённый аккаунт";
            user.Email = $"deleted-{user.Id}@deleted.invalid";
            user.PhoneNumber = null;
            user.IsPhoneVerified = false;
            user.IsEmailVerified = false;
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString("N"));
            user.RegistrationToken = null;
            user.RequestedBio = null;
            user.RequestedSpecialization = null;
            user.TrainerApprovalStatus = TrainerApprovalStatus.None;
            user.GatePassCode = null;
            user.GatePassExpiresAt = null;
            user.Role = UserRole.User;
            user.DeletedAt = _clock.UtcNow;
            user.RevokeTokens();
            await _users.SaveChangesAsync();
            return ServiceResult.Ok("Аккаунт удалён.");
        }, r => r.IsSuccess);

        if (result.IsSuccess) await _media.ReleaseAsync(coachImage);
        return result;
    }
}
