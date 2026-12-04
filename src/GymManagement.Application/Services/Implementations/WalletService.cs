using System.Globalization;
using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Options;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services;
using GymManagementApi.Services.Interfaces;
using Microsoft.Extensions.Options;

namespace GymManagementApi.Services.Implementations;

public class WalletService : IWalletService
{
    private const decimal MaxTopUp = 10_000m;
    private const decimal MaxBalance = 99_999_999.99m;

    private readonly IUserRepository _users;
    private readonly IWalletRepository _wallet;
    private readonly INotificationService _notifications;
    private readonly IAuditService _audit;
    private readonly IClubClock _clock;
    private readonly ClubOptions _club;

    public WalletService(IUserRepository users, IWalletRepository wallet, INotificationService notifications,
        IAuditService audit, IClubClock clock, IOptions<ClubOptions> club)
    {
        _users = users;
        _wallet = wallet;
        _notifications = notifications;
        _audit = audit;
        _clock = clock;
        _club = club.Value;
    }

    public async Task<ServiceResult<WalletDto>> GetWalletAsync(int userId)
    {
        var user = await _users.GetByIdAsync(userId);
        return user == null
            ? ServiceResult<WalletDto>.NotFound("Пользователь не найден.")
            : ServiceResult<WalletDto>.Success(await BuildAsync(user));
    }

    public async Task<ServiceResult<WalletDto>> TopUpAsync(int targetUserId, TopUpWalletDto dto, int actorUserId)
    {
        if (dto.Amount < 1m || dto.Amount > MaxTopUp)
        {
            return ServiceResult<WalletDto>.Failure($"Сумма пополнения должна быть от 1 до {MaxTopUp:0}.");
        }
        if (decimal.Round(dto.Amount, 2) != dto.Amount)
        {
            return ServiceResult<WalletDto>.Failure("Сумма пополнения должна содержать не более 2 знаков после запятой.");
        }

        var note = dto.Description?.Trim();
        if (note is { Length: > 200 }) note = note[..200];
        var amount = _club.CurrencySymbol + dto.Amount.ToString("0.##", CultureInfo.InvariantCulture);

        User? client = null;
        var result = await _users.ExecuteInTransactionAsync(async () =>
        {
            var user = await _users.GetByIdForUpdateAsync(targetUserId);
            if (user == null || user.DeletedAt != null) return ServiceResult<WalletDto>.NotFound("Клиент не найден.");
            if (user.Role != UserRole.User) return ServiceResult<WalletDto>.Failure("Пополнять кошелёк можно только клиентам клуба.");
            if (user.Balance + dto.Amount > MaxBalance) return ServiceResult<WalletDto>.Failure("Превышен максимальный баланс кошелька.");

            user.Balance += dto.Amount;
            await _wallet.AddTransactionAsync(new WalletTransaction
            {
                UserId = user.Id,
                Amount = dto.Amount,
                Description = string.IsNullOrEmpty(note) ? "Пополнение на ресепшене" : note,
                Type = WalletTransactionType.TopUp,
                ActorUserId = actorUserId,
                CreatedAt = _clock.UtcNow
            });
            await _notifications.StageAsync(user.Id, "Кошелёк пополнен", $"Зачислено {amount}.");
            await _audit.StageAsync(actorUserId, "wallet.topup", "User", user.Id, amount);
            await _wallet.SaveChangesAsync();
            client = user;
            return ServiceResult<WalletDto>.Success(await BuildAsync(user));
        }, r => r.IsSuccess);

        if (result.IsSuccess) await _notifications.SendEmailAsync(client, "кошелёк пополнен", $"Зачислено {amount}.");
        return result;
    }

    private async Task<WalletDto> BuildAsync(User user) => new()
    {
        Balance = user.Balance,
        Transactions = (await _wallet.GetTransactionsByUserIdAsync(user.Id, 30))
            .Select(t => new WalletTransactionDto
            {
                Id = t.Id,
                Amount = t.Amount,
                Description = t.Description,
                Type = t.Type.ToString(),
                CreatedAt = UtcDates.Normalize(t.CreatedAt)
            })
            .ToList()
    };
}
