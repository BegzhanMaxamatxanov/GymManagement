using GymManagementApi.Common;
using GymManagementApi.DTOs;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementApi.Controllers;

[Route("api/exercises")]
public class ExercisesController : ApiController
{
    private readonly IExerciseService _exercises;

    public ExercisesController(IExerciseService exercises) => _exercises = exercises;

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetAll([FromQuery] string? muscleGroup, [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int pageSize = PagedQuery.DefaultPageSize) =>
        Paged(await _exercises.GetPageAsync(muscleGroup, search, new PagedQuery(page, pageSize)));

    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<ActionResult<ExerciseDto>> GetById(int id) => FromResult(await _exercises.GetByIdAsync(id));

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ExerciseDto>> Create(CreateExerciseDto dto) => FromResult(await _exercises.CreateAsync(dto));

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ExerciseDto>> Update(int id, UpdateExerciseDto dto) => FromResult(await _exercises.UpdateAsync(id, dto));

    [HttpPut("{id:int}/media")]
    [Authorize(Roles = "Admin,Trainer")]
    public async Task<ActionResult<ExerciseDto>> UpdateMedia(int id, UpdateExerciseMediaDto dto) =>
        FromResult(await _exercises.UpdateMediaAsync(id, dto));

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id) => FromMessage(await _exercises.DeleteAsync(id));
}
