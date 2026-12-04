using System.Security.Cryptography;
using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Options;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace GymManagementApi.Services.Implementations;

public class CheckInService : ICheckInService
{
    private readonly ICheckInRepository _checkIns;
    private readonly IUserRepository _users;
    private readonly IMembershipRepository _memberships;
    private readonly IClubClock _clock;
    private readonly ClubOptions _club;

    public CheckInService(ICheckInRepository checkIns, IUserRepository users, IMembershipRepository memberships,
        IClubClock clock, IOptions<ClubOptions> club)
    {
        _checkIns = checkIns;
        _users = users;
        _memberships = memberships;
        _clock = clock;
        _club = club.Value;
    }

    public async Task<ServiceResult<GatePassDto>> IssuePassAsync(CurrentUser caller)
    {
        if (!caller.IsClient) return ServiceResult<GatePassDto>.Failure("Пропуск по абонементу нужен только клиентам клуба.");

        return await _users.ExecuteInTransactionAsync(async () =>
        {
            var user = await _users.GetByIdForUpdateAsync(caller.Id);
            if (user == null) return ServiceResult<GatePassDto>.NotFound("Пользователь не найден.");

            var now = _clock.UtcNow;
            await _memberships.AutoExpireAsync(user.Id, now);
            if (await _memberships.GetCurrentByUserIdAsync(user.Id, now) == null)
            {
                return ServiceResult<GatePassDto>.Failure(await NoAccessReasonAsync(user.Id));
            }

            string code;
            do
            {
                code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
            }
            while (await _users.GetByGatePassAsync(code, now) != null);

            user.GatePassCode = code;
            user.GatePassExpiresAt = now.AddSeconds(_club.GatePassLifetimeSeconds);
            await _users.SaveChangesAsync();
            return ServiceResult<GatePassDto>.Success(new GatePassDto(code, UtcDates.Normalize(user.GatePassExpiresAt.Value)));
        }, r => r.IsSuccess);
    }

    public async Task<ServiceResult<CheckInDto>> RegisterAsync(CreateCheckInDto dto, CurrentUser caller)
    {
        if (!caller.IsAdmin) return ServiceResult<CheckInDto>.Forbidden("Проход фиксирует администратор на ресепшене.");

        int userId;
        var code = dto.PassCode?.Trim();
        if (!string.IsNullOrEmpty(code))
        {
            var owner = await _users.GetByGatePassAsync(code, _clock.UtcNow);
            if (owner == null) return ServiceResult<CheckInDto>.NotFound("Код пропуска неверен или истёк.");
            userId = owner.Id;
        }
        else if (dto.UserId is > 0)
        {
            userId = dto.UserId.Value;
        }
        else
        {
            return ServiceResult<CheckInDto>.Failure("Введите код пропуска или выберите клиента.");
        }

        var gate = dto.Gate?.Trim() ?? string.Empty;
        if (gate.Length > 100) gate = gate[..100];
        var suffix = gate.Length > 0 ? $" • {gate}" : string.Empty;

        // A refused entry is written to the journal, so such results are committed as well.
        var logged = false;
        return await _users.ExecuteInTransactionAsync(async () =>
        {
            var user = await _users.GetByIdForUpdateAsync(userId);
            if (user == null || user.DeletedAt != null) return ServiceResult<CheckInDto>.NotFound("Клиент не найден.");
            if (user.Role != UserRole.User)
            {
                return ServiceResult<CheckInDto>.Failure("Проход по абонементу предназначен для клиентов. У персонала служебный доступ.");
            }

            var now = _clock.UtcNow;
            await _memberships.AutoExpireAsync(user.Id, now);
            var pass = await _memberships.GetCurrentByUserIdAsync(user.Id, now);
            var last = await _checkIns.GetLastGrantedAsync(user.Id);

            string? refusal = null;
            if (user.IsBlocked) refusal = "Аккаунт клиента заблокирован.";
            else if (pass == null) refusal = await NoAccessReasonAsync(user.Id);
            else if (last != null && now - UtcDates.Normalize(last.CheckInTime) < TimeSpan.FromMinutes(_club.AntiPassbackMinutes))
            {
                refusal = $"Повторный проход: этот клиент уже вошёл менее {_club.AntiPassbackMinutes} мин. назад.";
            }

            var checkIn = new CheckIn
            {
                UserId = user.Id,
                CheckInTime = now,
                Status = refusal == null ? CheckInStatus.Granted : CheckInStatus.Denied,
                Notes = (refusal == null ? $"Вход по абонементу ({pass!.Type})" : $"Отказ: {refusal}") + suffix
            };
            await _checkIns.AddAsync(checkIn);
            if (refusal == null)
            {
                user.GatePassCode = null;
                user.GatePassExpiresAt = null;
            }
            await _checkIns.SaveChangesAsync();
            logged = true;

            checkIn.User = user;
            return refusal == null
                ? ServiceResult<CheckInDto>.Success(ToDto(checkIn))
                : ServiceResult<CheckInDto>.Failure(refusal, StatusCodes.Status400BadRequest);
        }, r => r.IsSuccess || logged);
    }

    public async Task<IEnumerable<CheckInDto>> GetHistoryAsync(CurrentUser caller) =>
        (await _checkIns.GetHistoryAsync(caller.IsAdmin ? null : caller.Id, 50)).Select(ToDto);

    public async Task<GymLoadDto> GetLoadAsync() => new(
        await _checkIns.CountGrantedSinceAsync(_clock.UtcNow.AddHours(-2)),
        await _checkIns.CountGrantedSinceAsync(_clock.ToUtc(_clock.Today, TimeOnly.MinValue)));

    private async Task<string> NoAccessReasonAsync(int userId) =>
        await _memberships.GetFrozenByUserIdAsync(userId) != null
            ? "Абонемент заморожен. Разморозьте его, чтобы пройти в зал."
            : "Нет действующего абонемента.";

    private static CheckInDto ToDto(CheckIn c) => new()
    {
        Id = c.Id,
        UserId = c.UserId,
        UserName = c.User?.Name ?? string.Empty,
        UserEmail = c.User?.Email ?? string.Empty,
        CheckInTime = UtcDates.Normalize(c.CheckInTime),
        Status = c.Status.ToString(),
        Notes = c.Notes
    };
}
