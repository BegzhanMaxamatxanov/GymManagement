using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementApi.Controllers;

[Route("api/tariffs")]
public class TariffsController : ApiController
{
    private readonly ITariffService _tariffs;

    public TariffsController(ITariffService tariffs) => _tariffs = tariffs;

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<List<TariffDto>>> GetAll() =>
        Ok(await _tariffs.GetAllAsync(includeInactive: OptionalCaller is { IsAdmin: true }));

    [HttpPut("{type}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<TariffDto>> Update(MembershipType type, UpdateTariffDto dto) =>
        FromResult(await _tariffs.UpdateAsync(type, dto, Caller.Id));
}
