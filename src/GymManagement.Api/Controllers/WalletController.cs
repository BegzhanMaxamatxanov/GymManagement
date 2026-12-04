using GymManagementApi.DTOs;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementApi.Controllers;

[Route("api/wallet")]
[Authorize]
public class WalletController : ApiController
{
    private readonly IWalletService _wallet;

    public WalletController(IWalletService wallet) => _wallet = wallet;

    [HttpGet]
    [Authorize(Roles = "User")]
    public async Task<ActionResult<WalletDto>> Get() => FromResult(await _wallet.GetWalletAsync(Caller.Id));

    [HttpGet("{userId:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<WalletDto>> GetOf(int userId) => FromResult(await _wallet.GetWalletAsync(userId));

    /// <summary>Money enters a wallet only after the reception desk has received it.</summary>
    [HttpPost("admin-topup/{userId:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<WalletDto>> TopUp(int userId, TopUpWalletDto dto) =>
        FromResult(await _wallet.TopUpAsync(userId, dto, Caller.Id));
}
