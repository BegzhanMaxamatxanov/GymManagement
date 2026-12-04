using GymManagementApi.Common;
using GymManagementApi.DTOs;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementApi.Controllers;

[Route("api/analytics")]
[Authorize(Roles = "Admin")]
public class AnalyticsController : ApiController
{
    private readonly IAnalyticsService _analytics;
    private readonly IAuditService _audit;

    public AnalyticsController(IAnalyticsService analytics, IAuditService audit)
    {
        _analytics = analytics;
        _audit = audit;
    }

    [HttpGet("summary")]
    public async Task<ActionResult<AnalyticsSummaryDto>> GetSummary() => Ok(await _analytics.GetSummaryAsync());

    [HttpGet("revenue")]
    public async Task<ActionResult<RevenueReportDto>> GetRevenue([FromQuery] string? from, [FromQuery] string? to) =>
        FromResult(await _analytics.GetRevenueAsync(from, to));

    [HttpGet("revenue.csv")]
    public async Task<IActionResult> ExportRevenue([FromQuery] string? from, [FromQuery] string? to)
    {
        var result = await _analytics.ExportRevenueAsync(from, to);
        return result.IsSuccess ? File(result.Data!.Content, "text/csv; charset=utf-8", result.Data.FileName) : Error(result);
    }

    [HttpGet("/api/audit")]
    public async Task<IActionResult> GetAudit([FromQuery] int page = 1, [FromQuery] int pageSize = 100) =>
        Paged(await _audit.GetPageAsync(new PagedQuery(page, pageSize)));
}
