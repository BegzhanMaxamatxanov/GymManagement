using GymManagementApi.DTOs;
using GymManagementApi.Infrastructure;
using GymManagementApi.Services;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GymManagementApi.Controllers;

[Route("api/auth")]
public class AuthController : ApiController
{
    private readonly IAuthService _auth;
    private readonly IRegistrationService _registration;
    private readonly IJwtService _jwt;

    public AuthController(IAuthService auth, IRegistrationService registration, IJwtService jwt)
    {
        _auth = auth;
        _registration = registration;
        _jwt = jwt;
    }

    [HttpPost("start-register")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimits.Auth)]
    public async Task<ActionResult<OtpChallengeResponseDto>> StartRegister(StartRegisterDto dto) =>
        FromResult(await _registration.StartAsync(dto));

    [HttpPost("verify-register-email")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimits.Auth)]
    public async Task<ActionResult<VerifyRegisterEmailResponseDto>> VerifyRegisterEmail(VerifyRegisterEmailDto dto) =>
        FromResult(await _registration.VerifyEmailAsync(dto));

    [HttpPost("complete-register")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimits.Auth)]
    public async Task<ActionResult<AuthResponseDto>> CompleteRegister(CompleteRegisterDto dto) =>
        SignedIn(await _registration.CompleteAsync(dto));

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimits.Auth)]
    public async Task<ActionResult<OtpChallengeResponseDto>> Login(LoginDto dto) => SignedIn(await _auth.LoginAsync(dto));

    [HttpPost("resend-login-otp")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimits.Auth)]
    public async Task<ActionResult<OtpChallengeResponseDto>> ResendLoginOtp(ResendLoginOtpDto dto) =>
        FromResult(await _auth.ResendLoginOtpAsync(dto));

    [HttpPost("verify-login-otp")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimits.Auth)]
    public async Task<ActionResult<AuthResponseDto>> VerifyLoginOtp(VerifyLoginOtpDto dto) =>
        SignedIn(await _auth.VerifyLoginOtpAsync(dto));

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimits.Auth)]
    public async Task<ActionResult<ChallengeDto>> ForgotPassword(ForgotPasswordDto dto) =>
        FromResult(await _auth.ForgotPasswordAsync(dto));

    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimits.Auth)]
    public async Task<IActionResult> ResetPassword(ResetPasswordDto dto) => FromMessage(await _auth.ResetPasswordAsync(dto));

    [HttpPost("logout")]
    [AllowAnonymous]
    public IActionResult Logout()
    {
        AuthCookie.Delete(HttpContext);
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<AuthResponseDto>> Me() => FromResult(await _auth.GetCurrentUserAsync(Caller.Id));

    [HttpPut("me")]
    [Authorize]
    public async Task<ActionResult<AuthResponseDto>> UpdateProfile(UpdateProfileDto dto) =>
        SignedIn(await _auth.UpdateProfileAsync(Caller.Id, dto));

    [HttpPost("me/email")]
    [Authorize]
    [EnableRateLimiting(RateLimits.Auth)]
    public async Task<ActionResult<ChallengeDto>> RequestEmailChange(RequestEmailChangeDto dto) =>
        FromResult(await _auth.RequestEmailChangeAsync(Caller.Id, dto));

    [HttpPost("me/email/confirm")]
    [Authorize]
    [EnableRateLimiting(RateLimits.Auth)]
    public async Task<ActionResult<AuthResponseDto>> ConfirmEmailChange(ConfirmEmailChangeDto dto) =>
        SignedIn(await _auth.ConfirmEmailChangeAsync(Caller.Id, dto));

    [HttpDelete("me")]
    [Authorize]
    public async Task<IActionResult> DeleteAccount(DeleteAccountDto dto)
    {
        var result = await _auth.DeleteOwnAccountAsync(Caller.Id, dto);
        if (result.IsSuccess) AuthCookie.Delete(HttpContext);
        return FromMessage(result);
    }

    /// <summary>Mirrors a freshly issued token into the browser's session cookie.</summary>
    private ActionResult<T> SignedIn<T>(ServiceResult<T> result) where T : AuthResponseDto
    {
        if (result.Data is { Token.Length: > 0 } session) AuthCookie.Append(HttpContext, session.Token, _jwt.Lifetime);
        return FromResult(result);
    }
}
