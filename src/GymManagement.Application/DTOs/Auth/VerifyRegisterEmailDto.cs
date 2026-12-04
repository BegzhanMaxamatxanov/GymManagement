namespace GymManagementApi.DTOs;

public class VerifyRegisterEmailDto
{
    public string ChallengeToken { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
}
