using GymManagementApi.DTOs;

namespace GymManagementApi.Services.Interfaces;

public interface IAuthService
{
    Task<ServiceResult<OtpChallengeResponseDto>> StartRegisterAsync(StartRegisterDto dto);
    Task<ServiceResult<VerifyRegisterEmailResponseDto>> VerifyRegisterEmailAsync(VerifyRegisterEmailDto dto);
    Task<ServiceResult<AuthResponseDto>> CompleteRegisterAsync(CompleteRegisterDto dto);
    Task<ServiceResult<UserSummaryDto>> CreateStaffAccountAsync(CreateStaffAccountDto dto);
    Task<ServiceResult<OtpChallengeResponseDto>> LoginAsync(LoginDto dto);
    Task<ServiceResult<OtpChallengeResponseDto>> ResendLoginOtpAsync(ResendLoginOtpDto dto);
    Task<ServiceResult<AuthResponseDto>> VerifyLoginOtpAsync(VerifyLoginOtpDto dto);
    Task<ServiceResult<AuthResponseDto>> GetCurrentUserAsync(int currentUserId);
    Task<ServiceResult<AuthResponseDto>> UpdateProfileAsync(int currentUserId, UpdateProfileDto dto);
}
