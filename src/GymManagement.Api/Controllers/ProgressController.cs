using GymManagementApi.DTOs;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementApi.Controllers;

[Route("api/progress")]
[Authorize]
public class ProgressController : ApiController
{
    private readonly IProgressService _progress;

    public ProgressController(IProgressService progress) => _progress = progress;

    [HttpGet]
    public async Task<ActionResult<ProgressDto>> Get() => Ok(await _progress.GetAsync(Caller.Id));

    [HttpPost("workouts/today")]
    public async Task<ActionResult<ProgressDto>> MarkToday() => Ok(await _progress.MarkTodayAsync(Caller.Id));

    [HttpPut("records/{lift}")]
    public async Task<ActionResult<ProgressDto>> SetRecord(string lift, SetRecordDto dto) =>
        FromResult(await _progress.SetRecordAsync(Caller.Id, lift, dto));
}
