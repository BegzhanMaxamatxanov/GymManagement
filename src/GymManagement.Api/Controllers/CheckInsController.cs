using GymManagementApi.DTOs;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementApi.Controllers;

[Route("api/check-ins")]
[Authorize(Roles = "User,Admin")]
public class CheckInsController : ApiController
{
    private readonly ICheckInService _checkIns;

    public CheckInsController(ICheckInService checkIns) => _checkIns = checkIns;

    [HttpPost("pass")]
    [Authorize(Roles = "User")]
    public async Task<ActionResult<GatePassDto>> IssuePass() => FromResult(await _checkIns.IssuePassAsync(Caller));

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<CheckInDto>> Register(CreateCheckInDto dto) => FromResult(await _checkIns.RegisterAsync(dto, Caller));

    [HttpGet]
    public async Task<ActionResult<IEnumerable<CheckInDto>>> GetHistory() => Ok(await _checkIns.GetHistoryAsync(Caller));
}
