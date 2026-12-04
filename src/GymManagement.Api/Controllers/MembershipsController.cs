using GymManagementApi.Common;
using GymManagementApi.DTOs;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementApi.Controllers;

[Route("api/memberships")]
[Authorize(Roles = "User,Admin")]
public class MembershipsController : ApiController
{
    private readonly IMembershipService _memberships;

    public MembershipsController(IMembershipService memberships) => _memberships = memberships;

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] int page = 1, [FromQuery] int pageSize = PagedQuery.DefaultPageSize) =>
        Paged(await _memberships.GetPageAsync(Caller, new PagedQuery(page, pageSize)));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<MembershipDto>> GetById(int id) => FromResult(await _memberships.GetByIdAsync(id, Caller));

    [HttpPost]
    public async Task<ActionResult<MembershipDto>> Create(CreateMembershipDto dto) =>
        FromResult(await _memberships.CreateAsync(dto, Caller));

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<MembershipDto>> Update(int id, UpdateMembershipDto dto) =>
        FromResult(await _memberships.UpdateAsync(id, dto, Caller));

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Cancel(int id) => FromMessage(await _memberships.CancelAsync(id, Caller));

    [HttpPost("{id:int}/freeze")]
    public async Task<ActionResult<MembershipDto>> Freeze(int id) => FromResult(await _memberships.FreezeAsync(id, Caller));

    [HttpPost("{id:int}/unfreeze")]
    public async Task<ActionResult<MembershipDto>> Unfreeze(int id) => FromResult(await _memberships.UnfreezeAsync(id, Caller));
}
