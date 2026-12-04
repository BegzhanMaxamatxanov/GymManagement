using GymManagementApi.DTOs;
using GymManagementApi.Options;
using GymManagementApi.Services;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using System.Globalization;

namespace GymManagementApi.Controllers;

[Route("api/club")]
public class ClubController : ApiController
{
    private readonly ICheckInService _checkIns;
    private readonly IClubClock _clock;
    private readonly ClubOptions _options;

    public ClubController(ICheckInService checkIns, IClubClock clock, IOptions<ClubOptions> options)
    {
        _checkIns = checkIns;
        _clock = clock;
        _options = options.Value;
    }

    /// <summary>Rules the client needs to render schedules and prices.</summary>
    [HttpGet]
    [AllowAnonymous]
    public ActionResult<ClubInfoDto> GetInfo() => Ok(new ClubInfoDto(
        _options.CurrencySymbol,
        _options.TimeZoneId,
        _clock.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        _options.OpenHour,
        _options.CloseHour,
        _options.BookingHorizonDays,
        _options.CancellationCutoffHours,
        _options.FreezeDays,
        Enumerable.Range(_options.OpenHour, _options.CloseHour - _options.OpenHour).Select(h => $"{h:00}:00").ToList()));

    /// <summary>Real visits only; no personal data.</summary>
    [HttpGet("load")]
    [AllowAnonymous]
    public async Task<ActionResult<GymLoadDto>> GetLoad() => Ok(await _checkIns.GetLoadAsync());
}
