using GymManagementApi.Services;
using GymManagementApi.DTOs;

namespace GymManagementApi.Services.Interfaces;

public interface IWalletService
{
    Task<ServiceResult<WalletDto>> GetWalletAsync(int userId);

    /// <summary>Credits a client's wallet for money received by the club. Administrators only.</summary>
    Task<ServiceResult<WalletDto>> TopUpAsync(int targetUserId, TopUpWalletDto dto, int actorUserId);
}
