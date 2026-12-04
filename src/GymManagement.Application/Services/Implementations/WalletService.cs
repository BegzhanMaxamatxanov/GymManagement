using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Http;

namespace GymManagementApi.Services.Implementations;

public class WalletService : IWalletService
{
    private readonly IUserRepository _userRepository;
    private readonly IWalletRepository _walletRepository;

    public WalletService(IUserRepository userRepository, IWalletRepository walletRepository)
    {
        _userRepository = userRepository;
        _walletRepository = walletRepository;
    }

    public async Task<ServiceResult<WalletDto>> GetWalletAsync(int userId)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null)
        {
            return ServiceResult<WalletDto>.Failure("User not found.", StatusCodes.Status404NotFound);
        }

        var transactions = await _walletRepository.GetTransactionsByUserIdAsync(user.Id, 30);

        return ServiceResult<WalletDto>.Success(new WalletDto
        {
            Balance = user.Balance,
            Transactions = transactions.Select(MapTransactionToDto).ToList()
        });
    }

    public Task<ServiceResult<WalletDto>> TopUpAsync(int userId, TopUpWalletDto dto) =>
        TopUpInternalAsync(userId, dto, requireClientRole: false, isAdminReception: false);

    public Task<ServiceResult<WalletDto>> AdminTopUpAsync(int targetUserId, TopUpWalletDto dto) =>
        TopUpInternalAsync(targetUserId, dto, requireClientRole: true, isAdminReception: true);

    private async Task<ServiceResult<WalletDto>> TopUpInternalAsync(int userId, TopUpWalletDto dto, bool requireClientRole, bool isAdminReception)
    {
        if (dto.Amount < 1m || dto.Amount > 10000m)
        {
            return ServiceResult<WalletDto>.Failure("Сумма пополнения должна быть от $1 до $10,000.", StatusCodes.Status400BadRequest);
        }

        if (decimal.Round(dto.Amount, 2) != dto.Amount)
        {
            return ServiceResult<WalletDto>.Failure("Сумма пополнения должна содержать не более 2 знаков после запятой.", StatusCodes.Status400BadRequest);
        }

        return await _userRepository.ExecuteInTransactionAsync(async () =>
        {
            var user = await _userRepository.GetByIdForUpdateAsync(userId);
            if (user == null)
            {
                return ServiceResult<WalletDto>.Failure("User not found.", StatusCodes.Status404NotFound);
            }

            if (requireClientRole && user.Role != UserRole.User)
            {
                return ServiceResult<WalletDto>.Failure("Пополнять кошелёк можно только клиентам клуба.", StatusCodes.Status400BadRequest);
            }

            if (user.Balance + dto.Amount > 99999999.99m)
            {
                return ServiceResult<WalletDto>.Failure("Превышен максимально допустимый баланс кошелька.", StatusCodes.Status400BadRequest);
            }

            user.Balance += dto.Amount;

            var methodMask = FormatPaymentMethodMask(dto.PaymentMethod, dto.CardNumber);
            var rawNote = dto.Description?.Trim();
            if (rawNote != null && rawNote.Length > 200)
            {
                rawNote = rawNote[..200];
            }

            var isGenericNote = string.IsNullOrWhiteSpace(rawNote) ||
                                rawNote.StartsWith("Top-Up via ", StringComparison.OrdinalIgnoreCase);

            var baseLabel = isAdminReception ? "Пополнение на ресепшене (Админ)" : "Пополнение баланса";
            var txDescription = isGenericNote
                ? $"{baseLabel}{methodMask}"
                : $"{baseLabel}{methodMask} — {rawNote}";

            var tx = new WalletTransaction
            {
                UserId = user.Id,
                Amount = dto.Amount,
                Description = txDescription,
                Type = "TopUp",
                CreatedAt = DateTime.UtcNow
            };

            await _walletRepository.AddTransactionAsync(tx);
            await _walletRepository.SaveChangesAsync();

            var recentTxs = await _walletRepository.GetTransactionsByUserIdAsync(user.Id, 30);

            return ServiceResult<WalletDto>.Success(new WalletDto
            {
                Balance = user.Balance,
                Transactions = recentTxs.Select(MapTransactionToDto).ToList()
            });
        }, r => r.IsSuccess);
    }

    private static string FormatPaymentMethodMask(string? paymentMethod, string? cardNumber)
    {
        var normalized = (paymentMethod ?? "Card").Trim().ToLowerInvariant();
        if (normalized == "card")
        {
            var digits = new string((cardNumber ?? string.Empty).Where(char.IsDigit).ToArray());
            return digits.Length >= 4
                ? $" (•••• {digits[^4..]})"
                : " (Банковская карта)";
        }

        if (normalized == "qr")
        {
            return " (QR / СБП)";
        }

        if (normalized is "pay" or "applepay" or "googlepay")
        {
            return " (Apple Pay / Google Pay)";
        }

        if (string.IsNullOrWhiteSpace(paymentMethod)) return " (Card)";
        var custom = paymentMethod.Trim();
        if (custom.Length > 50) custom = custom[..50];
        return $" ({custom})";
    }

    private static WalletTransactionDto MapTransactionToDto(WalletTransaction t) => new()
    {
        Id = t.Id,
        Amount = t.Amount,
        Description = t.Description,
        Type = t.Type,
        CreatedAt = t.CreatedAt
    };
}
