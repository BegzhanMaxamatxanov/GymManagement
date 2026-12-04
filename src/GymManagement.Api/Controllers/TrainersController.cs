using GymManagementApi.DTOs;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementApi.Controllers;

[Route("api/trainers")]
public class TrainersController : ApiController
{
    private readonly ITrainerService _trainers;

    public TrainersController(ITrainerService trainers) => _trainers = trainers;

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IEnumerable<TrainerDto>>> GetAll([FromQuery] bool includeArchived = false) =>
        Ok(await _trainers.GetAllAsync(OptionalCaller, includeArchived));

    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<ActionResult<TrainerDto>> GetById(int id) => FromResult(await _trainers.GetByIdAsync(id, OptionalCaller));

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<TrainerDto>> Create(CreateTrainerDto dto) => FromResult(await _trainers.CreateAsync(dto, Caller));

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<TrainerDto>> Update(int id, UpdateTrainerDto dto) =>
        FromResult(await _trainers.UpdateAsync(id, dto, Caller));

    [HttpPut("me")]
    [Authorize(Roles = "Trainer")]
    public async Task<ActionResult<TrainerDto>> UpdateOwnProfile(UpdateTrainerProfileDto dto) =>
        FromResult(await _trainers.UpdateOwnProfileAsync(Caller, dto));

    [HttpGet("me/clients")]
    [Authorize(Roles = "Trainer")]
    public async Task<ActionResult<List<ClientDto>>> GetOwnClients() => FromResult(await _trainers.GetOwnClientsAsync(Caller));

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Archive(int id) => FromMessage(await _trainers.ArchiveAsync(id, Caller));

    [HttpPost("{id:int}/restore")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<TrainerDto>> Restore(int id) => FromResult(await _trainers.RestoreAsync(id, Caller));
}
