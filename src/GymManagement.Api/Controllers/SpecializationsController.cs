using GymManagementApi.DTOs;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementApi.Controllers;

[Route("api/specializations")]
public class SpecializationsController : ApiController
{
    private readonly ISpecializationService _specializations;

    public SpecializationsController(ISpecializationService specializations) => _specializations = specializations;

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<List<SpecializationDto>>> GetAll() => Ok(await _specializations.GetAllAsync());

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<SpecializationDto>> Create(CreateSpecializationDto dto) =>
        FromResult(await _specializations.CreateAsync(dto, Caller.Id));

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id) => FromMessage(await _specializations.DeleteAsync(id, Caller.Id));
}
