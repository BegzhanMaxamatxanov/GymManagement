using GymManagementApi.Services;
using GymManagementApi.DTOs;

namespace GymManagementApi.Services.Interfaces;

public interface IAuthService
{
    Task<ServiceResult<OtpChallengeResponseDto>> LoginAsync(LoginDto dto);
    Task<ServiceResult<OtpChallengeResponseDto>> ResendLoginOtpAsync(ResendLoginOtpDto dto);
    Task<ServiceResult<AuthResponseDto>> VerifyLoginOtpAsync(VerifyLoginOtpDto dto);
    Task<ServiceResult<ChallengeDto>> ForgotPasswordAsync(ForgotPasswordDto dto);
    Task<ServiceResult> ResetPasswordAsync(ResetPasswordDto dto);
    Task<ServiceResult<AuthResponseDto>> GetCurrentUserAsync(int userId);
    Task<ServiceResult<AuthResponseDto>> UpdateProfileAsync(int userId, UpdateProfileDto dto);
    Task<ServiceResult<ChallengeDto>> RequestEmailChangeAsync(int userId, RequestEmailChangeDto dto);
    Task<ServiceResult<AuthResponseDto>> ConfirmEmailChangeAsync(int userId, ConfirmEmailChangeDto dto);
    Task<ServiceResult> DeleteOwnAccountAsync(int userId, DeleteAccountDto dto);
}
