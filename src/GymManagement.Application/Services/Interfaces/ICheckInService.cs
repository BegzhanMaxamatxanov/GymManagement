using GymManagementApi.DTOs;
using GymManagementApi.Services;

namespace GymManagementApi.Services.Interfaces;

public interface ICheckInService
{
    /// <summary>Issues a short-lived code the client shows at reception.</summary>
    Task<ServiceResult<GatePassDto>> IssuePassAsync(CurrentUser caller);

    /// <summary>Records a visit. Reception (administrator) only.</summary>
    Task<ServiceResult<CheckInDto>> RegisterAsync(CreateCheckInDto dto, CurrentUser caller);

    Task<IEnumerable<CheckInDto>> GetHistoryAsync(CurrentUser caller);
    Task<GymLoadDto> GetLoadAsync();
}
