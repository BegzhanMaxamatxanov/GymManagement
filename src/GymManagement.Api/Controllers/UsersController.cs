using GymManagementApi.Common;
using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementApi.Controllers;

[Route("api/users")]
[Authorize(Roles = "Admin")]
public class UsersController : ApiController
{
    private readonly IUserAdminService _users;
    private readonly IRegistrationService _registration;

    public UsersController(IUserAdminService users, IRegistrationService registration)
    {
        _users = users;
        _registration = registration;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] string? search, [FromQuery] UserRole? role,
        [FromQuery] int page = 1, [FromQuery] int pageSize = PagedQuery.DefaultPageSize) =>
        Paged(await _users.GetPageAsync(search, role, new PagedQuery(page, pageSize)));

    [HttpPost("staff")]
    public async Task<ActionResult<UserSummaryDto>> CreateStaff(CreateStaffAccountDto dto) =>
        FromResult(await _registration.CreateStaffAsync(dto, Caller.Id));

    [HttpPut("{id:int}/role")]
    public async Task<ActionResult<UserSummaryDto>> UpdateRole(int id, UpdateUserRoleDto dto) =>
        FromResult(await _users.ChangeRoleAsync(id, dto.Role, Caller));

    [HttpPut("{id:int}/blocked")]
    public async Task<ActionResult<UserSummaryDto>> SetBlocked(int id, SetBlockedDto dto) =>
        FromResult(await _users.SetBlockedAsync(id, dto.Blocked, Caller));

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id) => FromMessage(await _users.DeleteAsync(id, Caller));

    [HttpPost("{id:int}/approve-trainer")]
    public async Task<ActionResult<UserSummaryDto>> ApproveTrainer(int id) =>
        FromResult(await _users.ApproveTrainerAsync(id, Caller));

    [HttpPost("{id:int}/reject-trainer")]
    public async Task<ActionResult<UserSummaryDto>> RejectTrainer(int id) =>
        FromResult(await _users.RejectTrainerAsync(id, Caller));

    [HttpGet("invites")]
    public async Task<ActionResult<IEnumerable<StaffInviteDto>>> GetInvites() => Ok(await _users.GetInvitesAsync());

    [HttpPost("invites")]
    public async Task<ActionResult<StaffInviteDto>> CreateInvite(CreateStaffInviteDto dto) =>
        FromResult(await _users.CreateInviteAsync(dto, Caller));

    [HttpDelete("invites/{id:int}")]
    public async Task<IActionResult> DeleteInvite(int id) => FromMessage(await _users.DeleteInviteAsync(id, Caller));
}
