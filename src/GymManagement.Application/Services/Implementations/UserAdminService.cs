using System.Security.Cryptography;
using GymManagementApi.Common;
using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Http;

namespace GymManagementApi.Services.Implementations;

/// <inheritdoc />
public class UserAdminService : IUserAdminService
{
    private const string InviteAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int InviteSuffixLength = 10;
    private const string OwnAccount = "Это действие нельзя выполнить над собственным аккаунтом.";

    private readonly IUserRepository _users;
    private readonly ITrainerRepository _trainers;
    private readonly IStaffInviteRepository _invites;
    private readonly IMembershipLedger _ledger;
    private readonly IBookingCancellation _cancellation;
    private readonly IAccountCleanupService _cleanup;
    private readonly INotificationService _notifications;
    private readonly IAuditService _audit;
    private readonly IClubClock _clock;

    public UserAdminService(IUserRepository users, ITrainerRepository trainers, IStaffInviteRepository invites,
        IMembershipLedger ledger, IBookingCancellation cancellation, IAccountCleanupService cleanup,
        INotificationService notifications, IAuditService audit, IClubClock clock)
    {
        _users = users;
        _trainers = trainers;
        _invites = invites;
        _ledger = ledger;
        _cancellation = cancellation;
        _cleanup = cleanup;
        _notifications = notifications;
        _audit = audit;
        _clock = clock;
    }

    public async Task<PagedList<UserSummaryDto>> GetPageAsync(string? search, UserRole? role, PagedQuery page)
    {
        var now = _clock.UtcNow;
        return (await _users.GetPageWithDetailsAsync(search, role, page)).Map(u => u.ToSummary(now));
    }

    public Task<ServiceResult<UserSummaryDto>> ChangeRoleAsync(int userId, UserRole role, CurrentUser caller)
    {
        if (!Enum.IsDefined(role))
        {
            return Task.FromResult(ServiceResult<UserSummaryDto>.Failure("Некорректная роль пользователя."));
        }
        if (userId == caller.Id) return Task.FromResult(ServiceResult<UserSummaryDto>.Failure(OwnAccount));

        return WithUserAsync(userId, async user =>
        {
            if (user.Role == role) return null;
            await ApplyRoleAsync(user, role, caller);
            return null;
        });
    }

    public async Task<ServiceResult<UserSummaryDto>> ApproveTrainerAsync(int userId, CurrentUser caller)
    {
        User? applicant = null;
        var result = await WithUserAsync(userId, async user =>
        {
            if (user.TrainerApprovalStatus is not (TrainerApprovalStatus.Pending or TrainerApprovalStatus.Rejected))
            {
                return ServiceResult<UserSummaryDto>.Failure("У пользователя нет заявки тренера.");
            }
            await ApplyRoleAsync(user, UserRole.Trainer, caller);
            await _notifications.StageAsync(user.Id, "Заявка одобрена", "Вам открыт кабинет тренера. Войдите заново.");
            applicant = user;
            return null;
        });

        if (result.IsSuccess) await _notifications.SendEmailAsync(applicant, "заявка тренера одобрена", "Вам открыт кабинет тренера.");
        return result;
    }

    public async Task<ServiceResult<UserSummaryDto>> RejectTrainerAsync(int userId, CurrentUser caller)
    {
        User? applicant = null;
        var result = await WithUserAsync(userId, async user =>
        {
            if (user.TrainerApprovalStatus != TrainerApprovalStatus.Pending)
            {
                return ServiceResult<UserSummaryDto>.Failure("У пользователя нет заявки на рассмотрении.");
            }
            user.TrainerApprovalStatus = TrainerApprovalStatus.Rejected;
            await _notifications.StageAsync(user.Id, "Заявка отклонена", "Заявка тренера отклонена. Аккаунт атлета продолжает работать.");
            await _audit.StageAsync(caller.Id, "trainer.rejected", "User", user.Id, user.Email);
            applicant = user;
            return null;
        });

        if (result.IsSuccess) await _notifications.SendEmailAsync(applicant, "заявка тренера отклонена", "Аккаунт атлета продолжает работать.");
        return result;
    }

    public Task<ServiceResult<UserSummaryDto>> SetBlockedAsync(int userId, bool blocked, CurrentUser caller)
    {
        if (userId == caller.Id) return Task.FromResult(ServiceResult<UserSummaryDto>.Failure(OwnAccount));

        return WithUserAsync(userId, async user =>
        {
            if (user.IsBlocked == blocked) return null;
            user.IsBlocked = blocked;
            user.RevokeTokens();
            if (blocked)
            {
                user.GatePassCode = null;
                user.GatePassExpiresAt = null;
                await _cancellation.CancelUpcomingAsync(user.Id, null, "аккаунт заблокирован");
                var card = await _trainers.GetByUserIdAsync(user.Id);
                if (card != null) await _cancellation.CancelUpcomingAsync(null, card.Id, "тренер временно недоступен");
            }
            await _audit.StageAsync(caller.Id, blocked ? "account.blocked" : "account.unblocked", "User", user.Id, user.Email);
            return null;
        });
    }

    public Task<ServiceResult> DeleteAsync(int userId, CurrentUser caller) =>
        userId == caller.Id
            ? Task.FromResult(ServiceResult.Failure(OwnAccount))
            : _cleanup.AnonymizeAsync(userId, caller.Id);

    public async Task<IEnumerable<StaffInviteDto>> GetInvitesAsync() => (await _invites.GetAllAsync()).Select(ToDto);

    public async Task<ServiceResult<StaffInviteDto>> CreateInviteAsync(CreateStaffInviteDto dto, CurrentUser caller)
    {
        if (dto.Role != UserRole.Trainer)
        {
            return ServiceResult<StaffInviteDto>.Failure("Инвайт-коды выдаются только тренерам. Администратора создайте напрямую.");
        }
        if (dto.MaxUses is < 1 or > 100) return ServiceResult<StaffInviteDto>.Failure("Количество использований должно быть от 1 до 100.");
        if (dto.ExpiresInDays is < 1 or > 365) return ServiceResult<StaffInviteDto>.Failure("Срок действия кода должен быть от 1 до 365 дней.");

        var note = (dto.Note ?? string.Empty).Trim();
        var admin = await _users.GetByIdAsync(caller.Id);
        var invite = new StaffInvite
        {
            Code = $"TRN-{RandomNumberGenerator.GetString(InviteAlphabet, InviteSuffixLength)}",
            Role = UserRole.Trainer,
            Note = note.Length > 200 ? note[..200] : note,
            MaxUses = dto.MaxUses,
            IsActive = true,
            CreatedByUserId = caller.Id,
            CreatedByName = admin?.Name ?? "Admin",
            CreatedAt = _clock.UtcNow,
            // Codes always expire; two weeks unless the administrator chose otherwise.
            ExpiresAt = _clock.UtcNow.AddDays(dto.ExpiresInDays ?? 14)
        };
        await _invites.AddAsync(invite);
        await _invites.SaveChangesAsync();
        await _audit.StageAsync(caller.Id, "invite.created", "StaffInvite", invite.Id, $"max uses {invite.MaxUses}");
        await _invites.SaveChangesAsync();
        return ServiceResult<StaffInviteDto>.Success(ToDto(invite), StatusCodes.Status201Created);
    }

    public async Task<ServiceResult> DeleteInviteAsync(int id, CurrentUser caller)
    {
        var invite = await _invites.GetByIdAsync(id);
        if (invite == null) return ServiceResult.Failure("Инвайт-код не найден.", StatusCodes.Status404NotFound);
        await _audit.StageAsync(caller.Id, "invite.revoked", "StaffInvite", invite.Id);
        await _invites.DeleteAsync(invite);
        await _invites.SaveChangesAsync();
        return ServiceResult.Ok("Инвайт-код отозван и удалён.");
    }

    private async Task ApplyRoleAsync(User user, UserRole role, CurrentUser caller)
    {
        var previous = user.Role;

        if (previous == UserRole.Trainer && role != UserRole.Trainer)
        {
            var card = await _trainers.GetByUserIdTrackingAsync(user.Id);
            if (card != null)
            {
                card.IsArchived = true;
                await _cancellation.CancelUpcomingAsync(null, card.Id, "тренер больше не ведёт тренировки");
            }
        }

        if (previous == UserRole.User && role != UserRole.User)
        {
            await _ledger.CancelAllAsync(user, caller.Id);
            await _cancellation.CancelUpcomingAsync(user.Id, null, "аккаунт переведён в персонал");
            user.GatePassCode = null;
            user.GatePassExpiresAt = null;
        }

        user.Role = role;
        user.TrainerApprovalStatus = role == UserRole.Trainer ? TrainerApprovalStatus.Approved : TrainerApprovalStatus.None;
        if (role == UserRole.Trainer)
        {
            await TrainerCards.EnsureAsync(_trainers, user, user.RequestedSpecialization, user.RequestedExperienceYears, user.RequestedBio);
        }

        user.RevokeTokens();
        await _audit.StageAsync(caller.Id, "account.role", "User", user.Id, $"{previous} -> {role}");
    }

    /// <summary>Runs a change on a locked, registered account. A null from the action means success.</summary>
    private Task<ServiceResult<UserSummaryDto>> WithUserAsync(int userId, Func<User, Task<ServiceResult<UserSummaryDto>?>> action) =>
        _users.ExecuteInTransactionAsync(async () =>
        {
            var user = await _users.GetByIdForUpdateAsync(userId);
            if (user == null || user.DeletedAt != null) return ServiceResult<UserSummaryDto>.NotFound("Пользователь не найден.");
            if (!user.IsRegistrationCompleted)
            {
                return ServiceResult<UserSummaryDto>.Failure("Пользователь ещё не завершил регистрацию.");
            }

            if (await action(user) is { } failure) return failure;
            await _users.SaveChangesAsync();
            return ServiceResult<UserSummaryDto>.Success(user.ToSummary());
        }, r => r.IsSuccess);

    private static StaffInviteDto ToDto(StaffInvite i) => new()
    {
        Id = i.Id,
        Code = i.Code,
        Role = i.Role.ToString(),
        Note = i.Note,
        MaxUses = i.MaxUses,
        UsedCount = i.UsedCount,
        IsActive = i.IsActive,
        CreatedByName = i.CreatedByName,
        UsedByEmail = i.UsedByEmail,
        CreatedAt = i.CreatedAt,
        ExpiresAt = i.ExpiresAt,
        UsedAt = i.UsedAt
    };
}
