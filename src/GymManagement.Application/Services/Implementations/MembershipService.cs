using FluentValidation;
using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Http;

namespace GymManagementApi.Services.Implementations;

public class MembershipService : IMembershipService
{
    private readonly IMembershipRepository _membershipRepository;
    private readonly IUserRepository _userRepository;
    private readonly IWalletRepository _walletRepository;
    private readonly IValidator<CreateMembershipDto> _createValidator;
    private readonly IValidator<UpdateMembershipDto> _updateValidator;

    public MembershipService(
        IMembershipRepository membershipRepository,
        IUserRepository userRepository,
        IWalletRepository walletRepository,
        IValidator<CreateMembershipDto> createValidator,
        IValidator<UpdateMembershipDto> updateValidator)
    {
        _membershipRepository = membershipRepository;
        _userRepository = userRepository;
        _walletRepository = walletRepository;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    private static DateTime ToUtc(DateTime dt) =>
        dt.Kind == DateTimeKind.Local ? dt.ToUniversalTime() : DateTime.SpecifyKind(dt, DateTimeKind.Utc);

    public async Task AutoExpireMembershipsAsync(int? userId = null)
    {
        await _membershipRepository.AutoExpireAsync(userId, DateTime.UtcNow);
    }

    public async Task<IEnumerable<MembershipDto>> GetAllAsync(int currentUserId, string currentUserRole)
    {
        var targetUserId = currentUserRole == nameof(UserRole.Admin) ? (int?)null : currentUserId;
        await AutoExpireMembershipsAsync(targetUserId);

        var list = await _membershipRepository.GetAllAsync(targetUserId);
        return list.Select(MapToDto);
    }

    public async Task<ServiceResult<MembershipDto>> GetByIdAsync(int id, int currentUserId, string currentUserRole)
    {
        await AutoExpireMembershipsAsync();

        var m = await _membershipRepository.GetByIdAsync(id);
        if (m == null)
        {
            return ServiceResult<MembershipDto>.Failure($"Membership with ID '{id}' was not found.", StatusCodes.Status404NotFound);
        }

        if (currentUserRole != nameof(UserRole.Admin) && m.UserId != currentUserId)
        {
            return ServiceResult<MembershipDto>.Failure("You do not have permission to view this membership.", StatusCodes.Status403Forbidden);
        }

        return ServiceResult<MembershipDto>.Success(MapToDto(m));
    }

    public async Task<ServiceResult<MembershipDto>> CreateAsync(CreateMembershipDto dto, int currentUserId, string currentUserRole)
    {
        if (dto.UserId <= 0 && currentUserId > 0)
        {
            dto.UserId = currentUserId;
        }

        if (dto.StartDate == default)
        {
            dto.StartDate = DateTime.UtcNow;
        }

        var validation = await _createValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            var firstError = validation.Errors[0].ErrorMessage;
            return ServiceResult<MembershipDto>.Failure(firstError, StatusCodes.Status400BadRequest, validation.ToDictionary());
        }

        if (currentUserRole != nameof(UserRole.Admin) && dto.UserId != currentUserId)
        {
            return ServiceResult<MembershipDto>.Failure("You cannot create a membership for another user.", StatusCodes.Status403Forbidden);
        }

        return await _userRepository.ExecuteInTransactionAsync(async () =>
        {
            var user = await _userRepository.GetByIdForUpdateAsync(dto.UserId);
            if (user == null)
            {
                return ServiceResult<MembershipDto>.Failure($"User with ID '{dto.UserId}' was not found.", StatusCodes.Status404NotFound);
            }

            if (user.Role != UserRole.User)
            {
                return ServiceResult<MembershipDto>.Failure(
                    "Абонементы предназначены только для клиентов клуба. Персонал (тренеры и администраторы) имеет служебный доступ.",
                    StatusCodes.Status400BadRequest);
            }

            await AutoExpireMembershipsAsync(dto.UserId);

            var now = DateTime.UtcNow;
            decimal price = dto.Type == MembershipType.Yearly ? 149.0m : dto.Type == MembershipType.Quarterly ? 89.0m : 49.0m;
            var bypassWallet = currentUserRole == nameof(UserRole.Admin) && dto.PayAtReception;

            if (!bypassWallet && user.Balance < price)
            {
                return ServiceResult<MembershipDto>.Failure(
                    $"Недостаточно средств в кошельке APEX. Баланс: ${user.Balance:F2}, требуется: ${price:F2}. Пожалуйста, пополните кошелек.",
                    StatusCodes.Status400BadRequest);
            }

            int monthsToAdd = dto.Type == MembershipType.Yearly ? 12 : dto.Type == MembershipType.Quarterly ? 3 : 1;
            var tierName = dto.Type == MembershipType.Yearly ? "ELITE" : dto.Type == MembershipType.Quarterly ? "APEX PRO" : "STARTER";

            var existingActive = await _membershipRepository.GetActiveByUserIdAsync(dto.UserId, now);

            if (existingActive != null && existingActive.Type == dto.Type)
            {
                var otherActiveOrFrozen = await _membershipRepository.GetActiveOrFrozenListByUserIdAsync(dto.UserId);
                foreach (var prev in otherActiveOrFrozen)
                {
                    if (prev.Id != existingActive.Id)
                    {
                        prev.Status = MembershipStatus.Expired;
                        prev.FrozenAt = null;
                    }
                }

                var oldEnd = ToUtc(existingActive.EndDate);
                var newEnd = oldEnd.AddMonths(monthsToAdd);
                var addedDays = (int)Math.Round((newEnd - oldEnd).TotalDays);
                existingActive.EndDate = newEnd;

                if (!bypassWallet)
                {
                    user.Balance -= price;
                }

                var txExtend = new WalletTransaction
                {
                    UserId = user.Id,
                    Amount = bypassWallet ? 0m : -price,
                    Description = bypassWallet
                        ? $"Продление на ресепшене {tierName} (+{addedDays} дн. • ${price:F0})"
                        : $"Продление абонемента {tierName} (+{addedDays} дн.)",
                    Type = bypassWallet ? "Reception" : "Purchase",
                    CreatedAt = DateTime.UtcNow
                };

                await _walletRepository.AddTransactionAsync(txExtend);
                await _membershipRepository.SaveChangesAsync();

                return ServiceResult<MembershipDto>.Success(new MembershipDto
                {
                    Id = existingActive.Id,
                    UserId = existingActive.UserId,
                    UserName = user.Name,
                    UserEmail = user.Email,
                    StartDate = existingActive.StartDate,
                    EndDate = existingActive.EndDate,
                    Type = existingActive.Type.ToString(),
                    Status = existingActive.Status.ToString(),
                    FrozenAt = existingActive.FrozenAt,
                    FreezeCount = existingActive.FreezeCount
                });
            }

            var previousActiveOrFrozen = await _membershipRepository.GetActiveOrFrozenListByUserIdAsync(dto.UserId);
            foreach (var prev in previousActiveOrFrozen)
            {
                prev.Status = MembershipStatus.Expired;
                prev.FrozenAt = null;
            }

            var startUtc = ToUtc(dto.StartDate);
            if (startUtc < now)
            {
                startUtc = now;
            }
            var endUtc = startUtc.AddMonths(monthsToAdd);
            var initialStatus = endUtc < now ? MembershipStatus.Expired : MembershipStatus.Active;

            if (!bypassWallet)
            {
                user.Balance -= price;
            }

            var txNew = new WalletTransaction
            {
                UserId = user.Id,
                Amount = bypassWallet ? 0m : -price,
                Description = bypassWallet
                    ? $"Оплата на ресепшене ({tierName} • ${price:F0})"
                    : $"Покупка абонемента {tierName}",
                Type = bypassWallet ? "Reception" : "Purchase",
                CreatedAt = DateTime.UtcNow
            };

            await _walletRepository.AddTransactionAsync(txNew);

            var membership = new Membership
            {
                UserId = dto.UserId,
                StartDate = startUtc,
                EndDate = endUtc,
                Type = dto.Type,
                Status = initialStatus,
                FrozenAt = null,
                FreezeCount = 0
            };

            await _membershipRepository.AddAsync(membership);
            await _membershipRepository.SaveChangesAsync();

            return ServiceResult<MembershipDto>.Success(new MembershipDto
            {
                Id = membership.Id,
                UserId = membership.UserId,
                UserName = user.Name,
                UserEmail = user.Email,
                StartDate = membership.StartDate,
                EndDate = membership.EndDate,
                Type = membership.Type.ToString(),
                Status = membership.Status.ToString(),
                FrozenAt = membership.FrozenAt,
                FreezeCount = membership.FreezeCount
            }, StatusCodes.Status201Created);
        }, r => r.IsSuccess);
    }

    public async Task<ServiceResult<MembershipDto>> UpdateAsync(int id, UpdateMembershipDto dto, int currentUserId, string currentUserRole)
    {
        if (currentUserRole != nameof(UserRole.Admin))
        {
            return ServiceResult<MembershipDto>.Failure("Only administrators can modify memberships.", StatusCodes.Status403Forbidden);
        }

        var validation = await _updateValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            var firstError = validation.Errors[0].ErrorMessage;
            return ServiceResult<MembershipDto>.Failure(firstError, StatusCodes.Status400BadRequest, validation.ToDictionary());
        }

        await AutoExpireMembershipsAsync();

        var m = await _membershipRepository.GetByIdWithUserAsync(id);
        if (m == null)
        {
            return ServiceResult<MembershipDto>.Failure($"Membership with ID '{id}' was not found.", StatusCodes.Status404NotFound);
        }

        var now = DateTime.UtcNow;
        var targetStatus = dto.Status;
        var startUtc = ToUtc(dto.StartDate);
        var endUtc = ToUtc(dto.EndDate);

        if (endUtc < now && targetStatus == MembershipStatus.Active)
        {
            targetStatus = MembershipStatus.Expired;
        }

        if (targetStatus == MembershipStatus.Active)
        {
            var hasOtherActive = await _membershipRepository.HasOtherActiveMembershipAsync(m.UserId, id, now);
            if (hasOtherActive)
            {
                return ServiceResult<MembershipDto>.Failure("User already has an active membership", StatusCodes.Status400BadRequest);
            }
        }

        m.StartDate = startUtc;
        m.EndDate = endUtc;
        m.Type = dto.Type;
        m.Status = targetStatus;
        if (targetStatus != MembershipStatus.Frozen)
        {
            m.FrozenAt = null;
        }

        await _membershipRepository.SaveChangesAsync();

        return ServiceResult<MembershipDto>.Success(MapToDto(m));
    }

    public async Task<ServiceResult> DeleteAsync(int id, int currentUserId, string currentUserRole)
    {
        if (currentUserRole != nameof(UserRole.Admin))
        {
            return ServiceResult.Failure("Удалять абонементы может только администратор.", StatusCodes.Status403Forbidden);
        }

        var m = await _membershipRepository.GetByIdWithUserAsync(id);
        if (m == null)
        {
            return ServiceResult.Failure($"Membership with ID '{id}' was not found.", StatusCodes.Status404NotFound);
        }

        await _membershipRepository.DeleteAsync(m);
        await _membershipRepository.SaveChangesAsync();

        return ServiceResult.Ok("Membership deleted successfully.");
    }

    public async Task<ServiceResult<MembershipDto>> FreezeAsync(int id, int currentUserId, string currentUserRole)
    {
        var probe = await _membershipRepository.GetByIdAsync(id);
        if (probe == null)
        {
            return ServiceResult<MembershipDto>.Failure($"Membership with ID '{id}' was not found.", StatusCodes.Status404NotFound);
        }

        if (currentUserRole != nameof(UserRole.Admin) && probe.UserId != currentUserId)
        {
            return ServiceResult<MembershipDto>.Failure("You do not have permission to freeze this membership.", StatusCodes.Status403Forbidden);
        }

        return await _userRepository.ExecuteInTransactionAsync(async () =>
        {
            var user = await _userRepository.GetByIdForUpdateAsync(probe.UserId);
            if (user == null)
            {
                return ServiceResult<MembershipDto>.Failure($"User with ID '{probe.UserId}' was not found.", StatusCodes.Status404NotFound);
            }

            await AutoExpireMembershipsAsync(probe.UserId);

            var m = await _membershipRepository.GetByIdWithUserAsync(id);
            if (m == null)
            {
                return ServiceResult<MembershipDto>.Failure($"Membership with ID '{id}' was not found.", StatusCodes.Status404NotFound);
            }

            var now = DateTime.UtcNow;
            var currentEndUtc = ToUtc(m.EndDate);
            if (m.Status != MembershipStatus.Active || currentEndUtc < now)
            {
                return ServiceResult<MembershipDto>.Failure("Only active memberships can be frozen.", StatusCodes.Status400BadRequest);
            }

            if (m.FreezeCount >= 1)
            {
                return ServiceResult<MembershipDto>.Failure("Этот абонемент уже был заморожен ранее (максимум 1 заморозка на абонемент).", StatusCodes.Status400BadRequest);
            }

            m.Status = MembershipStatus.Frozen;
            m.FrozenAt = now;
            m.FreezeCount += 1;
            m.EndDate = currentEndUtc.AddDays(14);

            await _membershipRepository.SaveChangesAsync();

            return ServiceResult<MembershipDto>.Success(MapToDto(m));
        }, r => r.IsSuccess);
    }

    public async Task<ServiceResult<MembershipDto>> UnfreezeAsync(int id, int currentUserId, string currentUserRole)
    {
        var probe = await _membershipRepository.GetByIdAsync(id);
        if (probe == null)
        {
            return ServiceResult<MembershipDto>.Failure($"Membership with ID '{id}' was not found.", StatusCodes.Status404NotFound);
        }

        if (currentUserRole != nameof(UserRole.Admin) && probe.UserId != currentUserId)
        {
            return ServiceResult<MembershipDto>.Failure("You do not have permission to unfreeze this membership.", StatusCodes.Status403Forbidden);
        }

        return await _userRepository.ExecuteInTransactionAsync(async () =>
        {
            var user = await _userRepository.GetByIdForUpdateAsync(probe.UserId);
            if (user == null)
            {
                return ServiceResult<MembershipDto>.Failure($"User with ID '{probe.UserId}' was not found.", StatusCodes.Status404NotFound);
            }

            var m = await _membershipRepository.GetByIdWithUserAsync(id);
            if (m == null)
            {
                return ServiceResult<MembershipDto>.Failure($"Membership with ID '{id}' was not found.", StatusCodes.Status404NotFound);
            }

            if (m.Status != MembershipStatus.Frozen)
            {
                return ServiceResult<MembershipDto>.Failure("Only frozen memberships can be unfrozen.", StatusCodes.Status400BadRequest);
            }

            var now = DateTime.UtcNow;
            var startUtc = ToUtc(m.StartDate);
            var endUtc = ToUtc(m.EndDate);
            if (m.FrozenAt.HasValue)
            {
                var maxFreeze = TimeSpan.FromDays(14);
                var elapsed = now - ToUtc(m.FrozenAt.Value);
                if (elapsed < TimeSpan.Zero)
                {
                    elapsed = TimeSpan.Zero;
                }
                else if (elapsed > maxFreeze)
                {
                    elapsed = maxFreeze;
                }

                var unusedFreezeDays = maxFreeze - elapsed;
                endUtc -= unusedFreezeDays;
                if (endUtc < startUtc)
                {
                    endUtc = startUtc;
                }
            }

            m.EndDate = endUtc;
            m.FrozenAt = null;
            m.Status = endUtc < now ? MembershipStatus.Expired : MembershipStatus.Active;

            if (m.Status == MembershipStatus.Active)
            {
                var hasOtherActive = await _membershipRepository.HasOtherActiveMembershipAsync(m.UserId, m.Id, now);
                if (hasOtherActive)
                {
                    return ServiceResult<MembershipDto>.Failure("У пользователя уже есть другой активный абонемент.", StatusCodes.Status400BadRequest);
                }
            }

            await _membershipRepository.SaveChangesAsync();

            return ServiceResult<MembershipDto>.Success(MapToDto(m));
        }, r => r.IsSuccess);
    }

    private static MembershipDto MapToDto(Membership m) => new()
    {
        Id = m.Id,
        UserId = m.UserId,
        UserName = m.User?.Name ?? string.Empty,
        UserEmail = m.User?.Email ?? string.Empty,
        StartDate = ToUtc(m.StartDate),
        EndDate = ToUtc(m.EndDate),
        Type = m.Type.ToString(),
        Status = m.Status.ToString(),
        FrozenAt = m.FrozenAt.HasValue ? ToUtc(m.FrozenAt.Value) : null,
        FreezeCount = m.FreezeCount
    };
}
