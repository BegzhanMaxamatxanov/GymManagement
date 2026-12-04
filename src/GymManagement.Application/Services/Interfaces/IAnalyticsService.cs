using GymManagementApi.DTOs;
using GymManagementApi.Services;

namespace GymManagementApi.Services.Interfaces;

public sealed record CsvFile(string FileName, byte[] Content);

public interface IAnalyticsService
{
    Task<AnalyticsSummaryDto> GetSummaryAsync();

    /// <summary>Revenue between two club-local dates (inclusive); defaults to the current month.</summary>
    Task<ServiceResult<RevenueReportDto>> GetRevenueAsync(string? from, string? to);

    Task<ServiceResult<CsvFile>> ExportRevenueAsync(string? from, string? to);
}
