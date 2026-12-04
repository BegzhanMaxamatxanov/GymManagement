using GymManagementApi.Common;
using GymManagementApi.DTOs;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementApi.Controllers;

[Route("api/bookings")]
[Authorize]
public class BookingsController : ApiController
{
    private readonly IBookingService _bookings;

    public BookingsController(IBookingService bookings) => _bookings = bookings;

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] string? status, [FromQuery] int? trainerId,
        [FromQuery] string? date, [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int pageSize = PagedQuery.DefaultPageSize) =>
        Paged(await _bookings.GetPageAsync(Caller, new BookingQuery(status, trainerId, date, search), new PagedQuery(page, pageSize)));

    [HttpGet("slots")]
    public async Task<ActionResult<IEnumerable<string>>> GetBookedSlots([FromQuery] int trainerId, [FromQuery] string date) =>
        Ok(await _bookings.GetBookedSlotsAsync(trainerId, date));

    [HttpPost]
    [Authorize(Roles = "User,Admin")]
    public async Task<ActionResult<BookingDto>> Create(CreateBookingDto dto) => FromResult(await _bookings.CreateAsync(dto, Caller));

    [HttpPatch("{id:int}/status")]
    public async Task<ActionResult<BookingDto>> UpdateStatus(int id, UpdateBookingStatusDto dto) =>
        FromResult(await _bookings.UpdateStatusAsync(id, dto, Caller));

    [HttpPatch("{id:int}/reschedule")]
    public async Task<ActionResult<BookingDto>> Reschedule(int id, RescheduleBookingDto dto) =>
        FromResult(await _bookings.RescheduleAsync(id, dto, Caller));

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id) => FromMessage(await _bookings.DeleteAsync(id, Caller));
}
