using System.Security.Claims;
using GymManagementApi.DTOs;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementApi.Controllers;

[ApiController]
[Route("api/bookings")]
[Authorize]
public class BookingsController : ControllerBase
{
    private readonly IBookingService _bookingService;

    public BookingsController(IBookingService bookingService)
    {
        _bookingService = bookingService;
    }

    private int CurrentUserId =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    private string CurrentUserRole =>
        User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<BookingDto>>> GetAll(
        [FromQuery] string? status = null,
        [FromQuery] int? trainerId = null,
        [FromQuery] string? date = null,
        [FromQuery] string? search = null,
        [FromQuery] string? scope = null)
    {
        var items = await _bookingService.GetAllAsync(CurrentUserId, CurrentUserRole, status, trainerId, date, search, scope);
        return Ok(items);
    }

    [HttpGet("slots")]
    public async Task<ActionResult<IEnumerable<string>>> GetBookedSlots(
        [FromQuery] int trainerId,
        [FromQuery] string date)
    {
        var slots = await _bookingService.GetBookedSlotsAsync(trainerId, date);
        return Ok(slots);
    }

    [HttpPost]
    [Authorize(Roles = "User,Admin")]
    public async Task<ActionResult<BookingDto>> Create([FromBody] CreateBookingDto dto)
    {
        var result = await _bookingService.CreateAsync(dto, CurrentUserId, CurrentUserRole);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new ErrorResponse(result.StatusCode, result.ErrorMessage ?? "Не удалось создать запись.", result.ValidationErrors));
        }

        return StatusCode(StatusCodes.Status201Created, result.Data);
    }

    [HttpPatch("{id:int}/status")]
    public async Task<ActionResult<BookingDto>> UpdateStatus(int id, [FromBody] UpdateBookingStatusDto dto)
    {
        var result = await _bookingService.UpdateStatusAsync(id, dto, CurrentUserId, CurrentUserRole);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new ErrorResponse(result.StatusCode, result.ErrorMessage ?? "Не удалось обновить статус записи.", result.ValidationErrors));
        }

        return Ok(result.Data);
    }

    [HttpPatch("{id:int}/reschedule")]
    public async Task<ActionResult<BookingDto>> Reschedule(int id, [FromBody] RescheduleBookingDto dto)
    {
        var result = await _bookingService.RescheduleAsync(id, dto, CurrentUserId, CurrentUserRole);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new ErrorResponse(result.StatusCode, result.ErrorMessage ?? "Не удалось перенести запись.", result.ValidationErrors));
        }

        return Ok(result.Data);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _bookingService.DeleteAsync(id, CurrentUserId, CurrentUserRole);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new ErrorResponse(result.StatusCode, result.ErrorMessage ?? "Не удалось удалить запись."));
        }

        return Ok(new { statusCode = 200, message = result.ErrorMessage ?? "Запись удалена." });
    }
}
