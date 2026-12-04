namespace GymManagementApi.DTOs;

public class VerifyRegisterEmailResponseDto
{
    public bool Verified { get; set; } = true;
    public string RegistrationToken { get; set; } = string.Empty;
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}
