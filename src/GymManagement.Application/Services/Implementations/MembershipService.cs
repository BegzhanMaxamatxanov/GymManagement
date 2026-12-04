using System.Globalization;
using FluentValidation;
using GymManagementApi.Common;
using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Options;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace GymManagementApi.Services.Implementations;

public class MembershipService : IMembershipService
{
    private const int MaxDelayedStartDays = 30;

    private readonly IMembershipRepository _memberships;
    private readonly IMembershipPlanRepository _plans;
    private readonly IUserRepository _users;
    private readonly IWalletRepository _wallet;
    private readonly IPaymentRepository _payments;
    private readonly IMembershipLedger _ledger;
    private readonly INotificationService _notifications;
    private readonly IAuditService _audit;
    private readonly IClubClock _clock;
    private readonly ClubOptions _club;
    private readonly IValidator<CreateMembershipDto> _createValidator;
    private readonly IValidator<UpdateMembershipDto> _updateValidator;

    public MembershipService(
        IMembershipRepository memberships, IMembershipPlanRepository plans, IUserRepository users,
        IWalletRepository wallet, IPaymentRepository payments, IMembershipLedger ledger,
        INotificationService notifications, IAuditService audit, IClubClock clock, IOptions<ClubOptions> club,
        IValidator<CreateMembershipDto> createValidator, IValidator<UpdateMembershipDto> updateValidator)
    {
        _memberships = memberships;
        _plans = plans;
        _users = users;
        _wallet = wallet;
        _payments = payments;
        _ledger = ledger;
        _notifications = notifications;
        _audit = audit;
        _clock = clock;
        _club = club.Value;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    public async Task<PagedList<MembershipDto>> GetPageAsync(CurrentUser caller, PagedQuery page)
    {
        int? userId = caller.IsAdmin ? null : caller.Id;
        await _memberships.AutoExpireAsync(userId, _clock.UtcNow);
        return (await _memberships.GetPageAsync(userId, page)).Map(ToDto);
    }

    public async Task<ServiceResult<MembershipDto>> GetByIdAsync(int id, CurrentUser caller)
    {
        var membership = await _memberships.GetByIdAsync(id);
        if (membership == null || (!caller.IsAdmin && membership.UserId != caller.Id)) return Missing();
        await _memberships.AutoExpireAsync(membership.UserId, _clock.UtcNow);
        return ServiceResult<MembershipDto>.Success(ToDto((await _memberships.GetByIdAsync(id))!));
    }

    public async Task<ServiceResult<MembershipDto>> CreateAsync(CreateMembershipDto dto, CurrentUser caller)
    {
        if (!caller.IsAdmin || dto.UserId <= 0)
        {
            if (dto.UserId > 0 && dto.UserId != caller.Id)
            {
                return ServiceResult<MembershipDto>.Forbidden("Нельзя оформить абонемент другому пользователю.");
            }
            dto.UserId = caller.Id;
        }

        if (await _createValidator.CheckAsync<CreateMembershipDto, MembershipDto>(dto) is { } invalid) return invalid;
        if (dto.PayAtReception && !caller.IsAdmin)
        {
            return ServiceResult<MembershipDto>.Forbidden("Оплату на ресепшене оформляет администратор.");
        }

        User? buyer = null;
        string note = string.Empty;
        var result = await _users.ExecuteInTransactionAsync(async () =>
        {
            var user = await _users.GetByIdForUpdateAsync(dto.UserId);
            if (user == null || user.DeletedAt != null) return ServiceResult<MembershipDto>.NotFound("Клиент не найден.");
            if (user.Role != UserRole.User)
            {
                return ServiceResult<MembershipDto>.Failure(
                    "Абонементы предназначены только для клиентов клуба. У персонала служебный доступ.");
            }
            if (user.IsBlocked) return ServiceResult<MembershipDto>.Forbidden("Аккаунт клиента заблокирован.");

            var plan = await _plans.GetByTypeAsync(dto.Type);
            if (plan is not { IsActive: true }) return ServiceResult<MembershipDto>.Failure("Этот тариф сейчас не продаётся.");

            if (!dto.PayAtReception && user.Balance < plan.Price)
            {
                return ServiceResult<MembershipDto>.Failure(
                    $"Недостаточно средств в кошельке APEX. Баланс: {Money(user.Balance)}, требуется: {Money(plan.Price)}. Пополните кошелёк на ресепшене клуба.");
            }

            var now = _clock.UtcNow;
            await _memberships.AutoExpireAsync(user.Id, now);
            var live = await _memberships.GetLiveByUserIdAsync(user.Id, now);
            var last = live.OrderByDescending(m => m.EndDate).FirstOrDefault();

            Membership membership;
            var extended = last != null && last.Type == dto.Type;
            if (extended)
            {
                membership = last!;
                membership.EndDate = UtcDates.Normalize(membership.EndDate).AddMonths(plan.DurationMonths);
                // A renewal is a new paid period, so it brings its own freeze.
                if (membership.Status == MembershipStatus.Active) membership.FreezeCount = 0;
                membership.PricePaid += plan.Price;
            }
            else
            {
                DateTime start;
                if (last != null)
                {
                    // Never burn paid time: a different tariff starts when the current one ends.
                    start = UtcDates.Normalize(last.EndDate);
                }
                else
                {
                    var requested = dto.StartDate is { } value ? UtcDates.Normalize(value) : now;
                    if (requested > now.AddDays(MaxDelayedStartDays))
                    {
                        return ServiceResult<MembershipDto>.Failure($"Начало можно отложить не более чем на {MaxDelayedStartDays} дней.");
                    }
                    start = requested > now ? requested : now;
                }

                membership = new Membership
                {
                    UserId = user.Id,
                    Type = dto.Type,
                    Status = MembershipStatus.Active,
                    StartDate = start,
                    EndDate = start.AddMonths(plan.DurationMonths),
                    PricePaid = plan.Price
                };
                await _memberships.AddAsync(membership);
            }
            await _memberships.SaveChangesAsync();

            var queued = !extended && last != null;
            note = extended
                ? $"Абонемент {plan.Name} продлён до {Date(membership.EndDate)}."
                : queued
                    ? $"Абонемент {plan.Name} оплачен и начнётся {Date(membership.StartDate)}, после текущего."
                    : $"Абонемент {plan.Name} действует до {Date(membership.EndDate)}.";

            if (!dto.PayAtReception) user.Balance -= plan.Price;
            await _wallet.AddTransactionAsync(new WalletTransaction
            {
                UserId = user.Id,
                Amount = dto.PayAtReception ? 0m : -plan.Price,
                Description = dto.PayAtReception
                    ? $"Оплата на ресепшене: {plan.Name} ({Money(plan.Price)})"
                    : $"{(extended ? "Продление" : "Покупка")} абонемента {plan.Name}",
                Type = dto.PayAtReception ? WalletTransactionType.Reception : WalletTransactionType.Purchase,
                ActorUserId = caller.Id,
                CreatedAt = now
            });
            await _payments.AddAsync(new Payment
            {
                UserId = user.Id,
                MembershipId = membership.Id,
                Amount = plan.Price,
                Method = dto.PayAtReception ? PaymentMethod.Reception : PaymentMethod.Wallet,
                Description = $"{plan.Name}, {plan.DurationMonths} мес.",
                ActorUserId = caller.Id,
                CreatedAt = now
            });
            await _notifications.StageAsync(user.Id, "Оплата принята", note);
            if (caller.IsAdmin)
            {
                await _audit.StageAsync(caller.Id, "membership.sold", "Membership", membership.Id,
                    $"user {user.Id}, {plan.Name}, {Money(plan.Price)}{(dto.PayAtReception ? ", reception" : string.Empty)}");
            }
            await _memberships.SaveChangesAsync();

            buyer = user;
            membership.User = user;
            return ServiceResult<MembershipDto>.Success(ToDto(membership), StatusCodes.Status201Created);
        }, r => r.IsSuccess);

        if (result.IsSuccess) await _notifications.SendEmailAsync(buyer, "оплата абонемента", note);
        return result;
    }

    public async Task<ServiceResult<MembershipDto>> UpdateAsync(int id, UpdateMembershipDto dto, CurrentUser caller)
    {
        if (!caller.IsAdmin) return ServiceResult<MembershipDto>.Forbidden("Изменять абонементы может только администратор.");
        if (await _updateValidator.CheckAsync<UpdateMembershipDto, MembershipDto>(dto) is { } invalid) return invalid;

        return await WithLockedMembershipAsync(id, async (_, m) =>
        {
            var now = _clock.UtcNow;
            var start = UtcDates.Normalize(dto.StartDate);
            var end = UtcDates.Normalize(dto.EndDate);
            var status = end < now && dto.Status is MembershipStatus.Active or MembershipStatus.Frozen
                ? MembershipStatus.Expired
                : dto.Status;

            if (status == MembershipStatus.Cancelled && m.Status != MembershipStatus.Cancelled)
            {
                return ServiceResult<MembershipDto>.Failure("Для отмены используйте отмену абонемента: она рассчитывает возврат.");
            }

            if (status is MembershipStatus.Active or MembershipStatus.Frozen)
            {
                var live = await _memberships.GetLiveByUserIdAsync(m.UserId, now);
                if (live.Any(o => o.Id != m.Id && o.StartDate < end && o.EndDate > start))
                {
                    return ServiceResult<MembershipDto>.Conflict("Период пересекается с другим абонементом клиента.");
                }
            }

            if (status == MembershipStatus.Frozen && m.Status != MembershipStatus.Frozen)
            {
                if (start > now) return ServiceResult<MembershipDto>.Failure("Нельзя заморозить ещё не начавшийся абонемент.");
                m.FrozenAt = now;
                m.FreezeCount++;
            }
            else if (status != MembershipStatus.Frozen)
            {
                m.FrozenAt = null;
            }

            await _audit.StageAsync(caller.Id, "membership.updated", "Membership", m.Id,
                $"{m.Type}/{m.Status} {Date(m.StartDate)}-{Date(m.EndDate)} -> {dto.Type}/{status} {Date(start)}-{Date(end)}");
            m.StartDate = start;
            m.EndDate = end;
            m.Type = dto.Type;
            m.Status = status;
            await _memberships.SaveChangesAsync();
            return ServiceResult<MembershipDto>.Success(ToDto(m));
        });
    }

    public async Task<ServiceResult> CancelAsync(int id, CurrentUser caller)
    {
        if (!caller.IsAdmin) return ServiceResult.Failure("Отменять абонементы может только администратор.", StatusCodes.Status403Forbidden);

        User? owner = null;
        var note = string.Empty;
        var result = await WithLockedMembershipAsync(id, async (user, m) =>
        {
            if (m.Status is MembershipStatus.Cancelled or MembershipStatus.Expired)
            {
                return ServiceResult<MembershipDto>.Failure("Абонемент уже не действует.");
            }

            var refund = await _ledger.CancelWithRefundAsync(user, m, caller.Id);
            note = refund > 0
                ? $"Абонемент отменён. На кошелёк возвращено {Money(refund)}."
                : "Абонемент отменён.";
            await _notifications.StageAsync(user.Id, "Абонемент отменён", note);
            await _audit.StageAsync(caller.Id, "membership.cancelled", "Membership", m.Id, $"user {user.Id}, refund {Money(refund)}");
            await _memberships.SaveChangesAsync();
            owner = user;
            return ServiceResult<MembershipDto>.Success(ToDto(m));
        });

        if (!result.IsSuccess) return ServiceResult.Failure(result.ErrorMessage!, result.StatusCode);
        await _notifications.SendEmailAsync(owner, "абонемент отменён", note);
        return ServiceResult.Ok(note);
    }

    public Task<ServiceResult<MembershipDto>> FreezeAsync(int id, CurrentUser caller) =>
        WithLockedMembershipAsync(id, async (user, m) =>
        {
            if (!caller.IsAdmin && user.Id != caller.Id) return Missing();

            var now = _clock.UtcNow;
            if (m.Status != MembershipStatus.Active || m.EndDate < now || m.StartDate > now)
            {
                return ServiceResult<MembershipDto>.Failure("Заморозить можно только действующий абонемент.");
            }
            if (m.FreezeCount >= 1)
            {
                return ServiceResult<MembershipDto>.Failure("Заморозка уже использована (1 раз на оплаченный период).");
            }

            m.Status = MembershipStatus.Frozen;
            m.FrozenAt = now;
            m.FreezeCount++;
            await ShiftAsync(m, TimeSpan.FromDays(_club.FreezeDays), now);
            await _memberships.SaveChangesAsync();
            return ServiceResult<MembershipDto>.Success(ToDto(m));
        });

    public Task<ServiceResult<MembershipDto>> UnfreezeAsync(int id, CurrentUser caller) =>
        WithLockedMembershipAsync(id, async (user, m) =>
        {
            if (!caller.IsAdmin && user.Id != caller.Id) return Missing();
            if (m.Status != MembershipStatus.Frozen) return ServiceResult<MembershipDto>.Failure("Абонемент не заморожен.");

            var now = _clock.UtcNow;
            if (m.FrozenAt is { } frozenAt)
            {
                var allowance = TimeSpan.FromDays(_club.FreezeDays);
                var elapsed = now - UtcDates.Normalize(frozenAt);
                elapsed = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed > allowance ? allowance : elapsed;
                await ShiftAsync(m, elapsed - allowance, now);
            }

            m.FrozenAt = null;
            m.Status = m.EndDate < now ? MembershipStatus.Expired : MembershipStatus.Active;
            await _memberships.SaveChangesAsync();
            return ServiceResult<MembershipDto>.Success(ToDto(m));
        });

    /// <summary>Moves the end of a pass and drags the queued passes behind it.</summary>
    private async Task ShiftAsync(Membership membership, TimeSpan delta, DateTime now)
    {
        var live = await _memberships.GetLiveByUserIdAsync(membership.UserId, now);
        foreach (var later in live.Where(o => o.Id != membership.Id && o.StartDate > now))
        {
            later.StartDate += delta;
            later.EndDate += delta;
        }
        membership.EndDate = UtcDates.Normalize(membership.EndDate) + delta;
    }

    private async Task<ServiceResult<MembershipDto>> WithLockedMembershipAsync(
        int id, Func<User, Membership, Task<ServiceResult<MembershipDto>>> action)
    {
        var probe = await _memberships.GetByIdAsync(id);
        if (probe == null) return Missing();

        return await _users.ExecuteInTransactionAsync(async () =>
        {
            var user = await _users.GetByIdForUpdateAsync(probe.UserId);
            if (user == null) return Missing();
            await _memberships.AutoExpireAsync(user.Id, _clock.UtcNow);
            var membership = await _memberships.GetByIdWithUserAsync(id);
            return membership == null ? Missing() : await action(user, membership);
        }, r => r.IsSuccess);
    }

    private static ServiceResult<MembershipDto> Missing() => ServiceResult<MembershipDto>.NotFound("Абонемент не найден.");

    private string Money(decimal value) => _club.CurrencySymbol + value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string Date(DateTime value) => value.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    private MembershipDto ToDto(Membership m) => new()
    {
        Id = m.Id,
        UserId = m.UserId,
        UserName = m.User?.Name ?? string.Empty,
        UserEmail = m.User?.Email ?? string.Empty,
        StartDate = UtcDates.Normalize(m.StartDate),
        EndDate = UtcDates.Normalize(m.EndDate),
        Type = m.Type.ToString(),
        Status = m.Status.ToString(),
        IsUpcoming = m.Status == MembershipStatus.Active && UtcDates.Normalize(m.StartDate) > _clock.UtcNow,
        FrozenAt = m.FrozenAt is { } f ? UtcDates.Normalize(f) : null,
        FreezeCount = m.FreezeCount,
        PricePaid = m.PricePaid
    };
}
