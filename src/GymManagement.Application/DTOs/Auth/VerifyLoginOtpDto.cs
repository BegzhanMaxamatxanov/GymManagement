namespace GymManagementApi.DTOs;

public class VerifyLoginOtpDto
{
    public string ChallengeToken { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
}
