using GymManagementApi.DTOs;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementApi.Controllers;

[Route("api/workout-plans")]
[Authorize]
public class WorkoutPlansController : ApiController
{
    private readonly IWorkoutPlanService _plans;

    public WorkoutPlansController(IWorkoutPlanService plans) => _plans = plans;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<WorkoutPlanDto>>> GetAll() => Ok(await _plans.GetAllAsync(Caller));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<WorkoutPlanDto>> GetById(int id) => FromResult(await _plans.GetByIdAsync(id, Caller));

    [HttpPost]
    [Authorize(Roles = "Trainer,Admin")]
    public async Task<ActionResult<WorkoutPlanDto>> Create(CreateWorkoutPlanDto dto) => FromResult(await _plans.CreateAsync(dto, Caller));

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Trainer,Admin")]
    public async Task<ActionResult<WorkoutPlanDto>> Update(int id, UpdateWorkoutPlanDto dto) =>
        FromResult(await _plans.UpdateAsync(id, dto, Caller));

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Trainer,Admin")]
    public async Task<IActionResult> Delete(int id) => FromMessage(await _plans.DeleteAsync(id, Caller));

    [HttpGet("{id:int}/assignments")]
    [Authorize(Roles = "Trainer,Admin")]
    public async Task<ActionResult<List<PlanAssigneeDto>>> GetAssignees(int id) => FromResult(await _plans.GetAssigneesAsync(id, Caller));

    [HttpPost("{id:int}/assignments")]
    [Authorize(Roles = "Trainer,Admin")]
    public async Task<IActionResult> Assign(int id, AssignWorkoutPlanDto dto) => FromMessage(await _plans.AssignAsync(id, dto.UserId, Caller));

    [HttpDelete("{id:int}/assignments/{userId:int}")]
    [Authorize(Roles = "Trainer,Admin")]
    public async Task<IActionResult> Unassign(int id, int userId) => FromMessage(await _plans.UnassignAsync(id, userId, Caller));
}
