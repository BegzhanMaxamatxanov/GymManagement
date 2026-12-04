using System.Security.Claims;
using GymManagementApi.DTOs;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementApi.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    private int CurrentUserId =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    [HttpPost("start-register")]
    [AllowAnonymous]
    public async Task<ActionResult<OtpChallengeResponseDto>> StartRegister([FromBody] StartRegisterDto dto)
    {
        var result = await _authService.StartRegisterAsync(dto);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new ErrorResponse(result.StatusCode, result.ErrorMessage ?? "Не удалось начать регистрацию.", result.ValidationErrors));
        }

        return Ok(result.Data);
    }

    [HttpPost("verify-register-email")]
    [AllowAnonymous]
    public async Task<ActionResult<VerifyRegisterEmailResponseDto>> VerifyRegisterEmail([FromBody] VerifyRegisterEmailDto dto)
    {
        var result = await _authService.VerifyRegisterEmailAsync(dto);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new ErrorResponse(result.StatusCode, result.ErrorMessage ?? "Неверный код подтверждения.", result.ValidationErrors));
        }

        return Ok(result.Data);
    }

    [HttpPost("complete-register")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponseDto>> CompleteRegister([FromBody] CompleteRegisterDto dto)
    {
        var result = await _authService.CompleteRegisterAsync(dto);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new ErrorResponse(result.StatusCode, result.ErrorMessage ?? "Не удалось завершить регистрацию.", result.ValidationErrors));
        }

        return StatusCode(result.StatusCode, result.Data);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<OtpChallengeResponseDto>> Login([FromBody] LoginDto dto)
    {
        var result = await _authService.LoginAsync(dto);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new ErrorResponse(result.StatusCode, result.ErrorMessage ?? "Login failed.", result.ValidationErrors));
        }

        return Ok(result.Data);
    }

    [HttpPost("resend-login-otp")]
    [AllowAnonymous]
    public async Task<ActionResult<OtpChallengeResponseDto>> ResendLoginOtp([FromBody] ResendLoginOtpDto dto)
    {
        var result = await _authService.ResendLoginOtpAsync(dto);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new ErrorResponse(result.StatusCode, result.ErrorMessage ?? "Failed to resend verification code.", result.ValidationErrors));
        }

        return Ok(result.Data);
    }

    [HttpPost("verify-login-otp")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponseDto>> VerifyLoginOtp([FromBody] VerifyLoginOtpDto dto)
    {
        var result = await _authService.VerifyLoginOtpAsync(dto);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new ErrorResponse(result.StatusCode, result.ErrorMessage ?? "Invalid verification code.", result.ValidationErrors));
        }

        return Ok(result.Data);
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<AuthResponseDto>> GetCurrentUser()
    {
        var result = await _authService.GetCurrentUserAsync(CurrentUserId);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new ErrorResponse(result.StatusCode, result.ErrorMessage ?? "User not found.", result.ValidationErrors));
        }

        return Ok(result.Data);
    }

    [HttpPut("me")]
    [Authorize]
    public async Task<ActionResult<AuthResponseDto>> UpdateProfile([FromBody] UpdateProfileDto dto)
    {
        var result = await _authService.UpdateProfileAsync(CurrentUserId, dto);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new ErrorResponse(result.StatusCode, result.ErrorMessage ?? "Profile update failed.", result.ValidationErrors));
        }

        return Ok(result.Data);
    }
}
