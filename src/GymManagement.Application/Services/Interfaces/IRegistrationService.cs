using GymManagementApi.Services;
using GymManagementApi.DTOs;

namespace GymManagementApi.Services.Interfaces;

public interface IRegistrationService
{
    Task<ServiceResult<OtpChallengeResponseDto>> StartAsync(StartRegisterDto dto);
    Task<ServiceResult<VerifyRegisterEmailResponseDto>> VerifyEmailAsync(VerifyRegisterEmailDto dto);
    Task<ServiceResult<AuthResponseDto>> CompleteAsync(CompleteRegisterDto dto);
    Task<ServiceResult<UserSummaryDto>> CreateStaffAsync(CreateStaffAccountDto dto, int actorUserId);
}
